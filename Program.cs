namespace StaatsbladExtractor;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        if (!Akkoord.IsGegeven())
        {
            using var venster = new TekstVenster("Voorwaarden en disclaimer", Teksten.Lees("Disclaimer.txt"), vraagAkkoord: true);
            if (venster.ShowDialog() != DialogResult.Yes) return;
            Akkoord.Bewaar();
        }
        Application.Run(new HoofdVenster());
    }
}
