namespace StaatsbladExtractor;

/// <summary>Toont een tekst om te lezen, eventueel met de vraag om akkoord te gaan.</summary>
internal sealed class TekstVenster : Form
{
    public TekstVenster(string titel, string tekst, bool vraagAkkoord = false)
    {
        Text = titel;
        Font = new Font("Segoe UI", 10F);
        ClientSize = new Size(760, 600);
        MinimumSize = new Size(480, 360);
        StartPosition = vraagAkkoord ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent;
        ShowIcon = false;
        MinimizeBox = false;

        var vak = new TextBox
        {
            Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill,
            BackColor = SystemColors.Window, BorderStyle = BorderStyle.None, Text = tekst, TabStop = false
        };
        var rand = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14), BackColor = SystemColors.Window };
        rand.Controls.Add(vak);

        var knoppen = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(10)
        };
        if (vraagAkkoord)
        {
            // Geen AcceptButton: Enter mag niet vanzelf "akkoord" betekenen.
            knoppen.Controls.Add(Knop("Ik ga niet akkoord (afsluiten)", DialogResult.No));
            knoppen.Controls.Add(Knop("Ik ga akkoord", DialogResult.Yes));
        }
        else
        {
            var sluiten = Knop("Sluiten", DialogResult.OK);
            knoppen.Controls.Add(sluiten);
            AcceptButton = CancelButton = sluiten;
        }
        Controls.Add(rand);
        Controls.Add(knoppen);
        ActiveControl = vak;
        vak.Select(0, 0);
    }

    private static Button Knop(string tekst, DialogResult resultaat) => new()
    {
        Text = tekst, DialogResult = resultaat, AutoSize = true, Padding = new Padding(10, 4, 10, 4)
    };
}
