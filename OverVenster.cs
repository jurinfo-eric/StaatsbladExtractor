namespace StaatsbladExtractor;

/// <summary>De rubriek "Over": programma, disclaimer en licenties, elk op een eigen tabblad.</summary>
internal sealed class OverVenster : Form
{
    public OverVenster()
    {
        Text = "Over Staatsblad Extractor";
        Font = new Font("Segoe UI", 10F);
        ClientSize = new Size(760, 600);
        MinimumSize = new Size(480, 360);
        StartPosition = FormStartPosition.CenterParent;
        ShowIcon = false;
        MinimizeBox = false;

        var tabs = new TabControl { Dock = DockStyle.Fill };
        tabs.TabPages.Add(Tab("Over", $"Staatsblad Extractor, versie {Teksten.Versie}\r\n\r\n" + Teksten.Lees("Over.txt")));
        tabs.TabPages.Add(Tab("Disclaimer", Teksten.Lees("Disclaimer.txt")));
        tabs.TabPages.Add(Tab("Licenties", Teksten.Licenties()));

        var sluiten = new Button { Text = "Sluiten", DialogResult = DialogResult.OK, AutoSize = true, Padding = new Padding(10, 4, 10, 4) };
        var knoppen = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(10) };
        knoppen.Controls.Add(sluiten);
        AcceptButton = CancelButton = sluiten;

        Controls.Add(tabs);
        Controls.Add(knoppen);
    }

    private static TabPage Tab(string titel, string tekst)
    {
        var pagina = new TabPage(titel) { Padding = new Padding(12), BackColor = SystemColors.Window };
        pagina.Controls.Add(new TextBox
        {
            Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, MaxLength = int.MaxValue,
            BackColor = SystemColors.Window, BorderStyle = BorderStyle.None, Text = tekst
        });
        return pagina;
    }
}
