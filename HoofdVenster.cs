using System.Diagnostics;
using StaatsbladExtractor.Kern;

namespace StaatsbladExtractor;

internal sealed class HoofdVenster : Form
{
    private readonly TextBox _bestand = new() { ReadOnly = true, Dock = DockStyle.Fill };
    private readonly Button _kies = new() { Text = "Pdf kiezen...", AutoSize = true, Anchor = AnchorStyles.Left | AnchorStyles.Right, Padding = new Padding(8, 3, 8, 3) };
    private readonly TextBox _titel = new()
    {
        Dock = DockStyle.Fill, Enabled = false,
        PlaceholderText = "Plak of typ hier de titel, of een paar woorden eruit"
    };
    private readonly ListView _lijst = new()
    {
        Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false, ShowItemToolTips = true
    };
    private readonly Button _bewaar = new()
    {
        Text = "Akte opslaan als nieuwe pdf...", AutoSize = true, Padding = new Padding(12, 6, 12, 6), Enabled = false, Anchor = AnchorStyles.Right
    };
    private readonly CheckBox _openen = new() { Text = "Pdf openen na het opslaan", AutoSize = true, Checked = true, Anchor = AnchorStyles.Left };
    private readonly Label _status = new()
    {
        Dock = DockStyle.Fill, AutoSize = false, Height = 44, TextAlign = ContentAlignment.MiddleLeft,
        Text = "Kies eerst een pdf van het Belgisch Staatsblad."
    };
    private readonly System.Windows.Forms.Timer _wacht = new() { Interval = 250 };

    private string _pad = "";
    private List<Akte> _akten = new();

    public HoofdVenster()
    {
        Text = "Staatsblad Extractor";
        Font = new Font("Segoe UI", 10F);
        ClientSize = new Size(940, 620);
        MinimumSize = new Size(680, 460);
        StartPosition = FormStartPosition.CenterScreen;
        ShowIcon = false;
        AllowDrop = true;

        _lijst.Columns.Add("Titel", 660);
        _lijst.Columns.Add("Bladzijde", 110);
        _lijst.Columns.Add("Nummer", 110);

        var vlak = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 2, RowCount = 7 };
        vlak.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        vlak.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        for (int i = 0; i < 7; i++)
            vlak.RowStyles.Add(i == 4 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));

        vlak.Controls.Add(Kop("1. Pdf van het Staatsblad"), 0, 0);
        vlak.Controls.Add(_bestand, 0, 1);
        vlak.Controls.Add(_kies, 1, 1);
        vlak.Controls.Add(Kop("2. Titel van de wet, het besluit of de omzendbrief"), 0, 2);
        Breed(vlak, _titel, 3);
        Breed(vlak, _lijst, 4);
        Breed(vlak, _status, 5);
        vlak.Controls.Add(_openen, 0, 6);
        vlak.Controls.Add(_bewaar, 1, 6);

        var menu = new MenuStrip();
        menu.Items.Add("Handleiding", null, (_, _) => Toon(new TekstVenster("Handleiding", Teksten.Lees("Handleiding.txt"))));
        menu.Items.Add("Disclaimer", null, (_, _) => Toon(new TekstVenster("Disclaimer", Teksten.Lees("Disclaimer.txt"))));
        menu.Items.Add("Over", null, (_, _) => Toon(new OverVenster()));
        Controls.Add(vlak);
        Controls.Add(menu);
        MainMenuStrip = menu;

        _kies.Click += async (_, _) => await KiesBestand();
        _wacht.Tick += (_, _) => Zoek();
        _titel.TextChanged += (_, _) => { _wacht.Stop(); _wacht.Start(); };
        _titel.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            Zoek();
            Bewaar();
        };
        _lijst.SelectedIndexChanged += (_, _) => _bewaar.Enabled = Gekozen != null;
        _lijst.DoubleClick += (_, _) => Bewaar();
        _bewaar.Click += (_, _) => Bewaar();
        DragEnter += (_, e) => e.Effect = GesleeptePdf(e) != null && _kies.Enabled ? DragDropEffects.Copy : DragDropEffects.None;
        DragDrop += async (_, e) => { if (GesleeptePdf(e) is { } pad) await Laad(pad); };
    }

    private Akte? Gekozen => _lijst.SelectedItems.Count > 0 ? (Akte)_lijst.SelectedItems[0].Tag! : null;

    private static Label Kop(string tekst) => new()
    {
        Text = tekst, AutoSize = true, Font = new Font("Segoe UI", 10F, FontStyle.Bold), Margin = new Padding(3, 8, 3, 4)
    };

    private static void Breed(TableLayoutPanel vlak, Control onderdeel, int rij)
    {
        vlak.Controls.Add(onderdeel, 0, rij);
        vlak.SetColumnSpan(onderdeel, 2);
    }

    private void Toon(Form venster)
    {
        using (venster) venster.ShowDialog(this);
    }

    private static string? GesleeptePdf(DragEventArgs e) =>
        (e.Data?.GetData(DataFormats.FileDrop) as string[])?.FirstOrDefault(p => p.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase));

    private async Task KiesBestand()
    {
        using var kiezer = new OpenFileDialog { Title = "Kies een pdf van het Belgisch Staatsblad", Filter = "Pdf-bestanden (*.pdf)|*.pdf" };
        if (kiezer.ShowDialog(this) == DialogResult.OK) await Laad(kiezer.FileName);
    }

    private async Task Laad(string pad)
    {
        _kies.Enabled = _titel.Enabled = _bewaar.Enabled = false;
        _lijst.Items.Clear();
        _akten = new List<Akte>();
        _pad = pad;
        _bestand.Text = pad;
        UseWaitCursor = true;
        var voortgang = new Progress<int>(p => { if (UseWaitCursor) _status.Text = $"De pdf wordt gelezen: {p} %"; });
        try
        {
            _akten = await Task.Run(() => StaatsbladLezer.Lees(pad, voortgang));
            UseWaitCursor = false;
            if (_akten.Count == 0)
            {
                _status.Text = "In deze pdf zijn geen wetten of besluiten herkend. Is het wel een pdf van het Belgisch Staatsblad?";
                return;
            }
            _titel.Enabled = true;
            _titel.Focus();
            Zoek();
        }
        catch (Exception fout)
        {
            UseWaitCursor = false;
            _status.Text = "De pdf kon niet worden gelezen.";
            Fout("De pdf kon niet worden gelezen.", fout);
        }
        finally
        {
            UseWaitCursor = false;
            _kies.Enabled = true;
        }
    }

    private void Zoek()
    {
        _wacht.Stop();
        if (_akten.Count == 0) return;
        bool leeg = string.IsNullOrWhiteSpace(_titel.Text);
        var treffers = leeg ? _akten.Select(a => new TitelZoeker.Treffer(a, 0)).ToList() : TitelZoeker.Zoek(_akten, _titel.Text);

        _lijst.BeginUpdate();
        _lijst.Items.Clear();
        foreach (var t in treffers)
            _lijst.Items.Add(new ListViewItem(new[] { t.Akte.Titel, t.Akte.Bladzijden, t.Akte.Numac })
            {
                Tag = t.Akte, ToolTipText = string.Join("\n\n", t.Akte.Titels)
            });
        _lijst.EndUpdate();
        _bewaar.Enabled = false;

        if (leeg)
        {
            _status.Text = $"{_akten.Count} akten gevonden in deze pdf. Geef een titel in of kies er een uit de lijst.";
            return;
        }
        if (treffers.Count == 0)
        {
            _status.Text = "Geen akte gevonden met deze titel. Probeer enkele kenmerkende woorden of maak het vak leeg voor de volledige lijst.";
            return;
        }

        // Alleen vanzelf kiezen als er een duidelijke winnaar is.
        bool duidelijk = treffers[0].Score >= TitelZoeker.Drempel
            && (treffers.Count == 1 || treffers[0].Score - treffers[1].Score > 0.1);
        if (duidelijk)
        {
            _lijst.Items[0].Selected = true;
            _status.Text = $"Gevonden: bladzijde {treffers[0].Akte.Bladzijden}. Klik op opslaan of druk op Enter.";
        }
        else
        {
            _status.Text = "Meerdere akten lijken op deze titel. Klik de juiste aan in de lijst.";
        }
    }

    private void Bewaar()
    {
        if (Gekozen is not { } akte) return;
        using var kiezer = new SaveFileDialog
        {
            Title = "Akte opslaan als",
            Filter = "Pdf-bestanden (*.pdf)|*.pdf",
            DefaultExt = "pdf",
            InitialDirectory = Path.GetDirectoryName(_pad),
            FileName = KorteTitel.MaakUniek(akte, _akten) + ".pdf"
        };
        if (kiezer.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            Cursor = Cursors.WaitCursor;
            AkteSchrijver.Bewaar(_pad, akte, kiezer.FileName);
            _status.Text = "Opgeslagen: " + kiezer.FileName;
        }
        catch (Exception fout)
        {
            Fout("De akte kon niet worden opgeslagen.", fout);
            return;
        }
        finally
        {
            Cursor = Cursors.Default;
        }

        if (!_openen.Checked) return;
        try
        {
            Process.Start(new ProcessStartInfo(kiezer.FileName) { UseShellExecute = true });
        }
        catch (System.ComponentModel.Win32Exception)
        {
            _status.Text += " (er is geen programma ingesteld om pdf's te openen)";
        }
    }

    private void Fout(string tekst, Exception fout) =>
        MessageBox.Show(this, $"{tekst}\n\n{fout.Message}", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
}
