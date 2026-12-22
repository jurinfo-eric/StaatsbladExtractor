using System.Reflection;
using System.Text;

namespace StaatsbladExtractor;

/// <summary>De teksten die in het programma zelf zijn ingebouwd.</summary>
internal static class Teksten
{
    private static readonly Assembly Programma = Assembly.GetExecutingAssembly();

    public static string Versie => Programma.GetName().Version?.ToString(3) ?? "";

    public static string Lees(string naam)
    {
        using var stroom = Programma.GetManifestResourceStream(naam)
            ?? throw new InvalidOperationException($"De ingebouwde tekst {naam} ontbreekt.");
        using var lezer = new StreamReader(stroom, Encoding.UTF8);
        return lezer.ReadToEnd().ReplaceLineEndings("\r\n");
    }

    public static string Licenties()
    {
        var sb = new StringBuilder(Lees("Onderdelen.txt"));
        foreach (string naam in Programma.GetManifestResourceNames().Where(n => n.StartsWith("Licenties/")).Order())
        {
            sb.Append("\r\n\r\n").Append('=', 70).Append("\r\n");
            sb.Append(Path.GetFileNameWithoutExtension(naam)).Append("\r\n");
            sb.Append('=', 70).Append("\r\n\r\n").Append(Lees(naam));
        }
        return sb.ToString();
    }
}

/// <summary>Onthoudt in een klein tekstbestand dat de gebruiker akkoord ging met de voorwaarden.</summary>
internal static class Akkoord
{
    private static readonly string Pad = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StaatsbladExtractor", "akkoord.txt");

    public static bool IsGegeven() => File.Exists(Pad);

    public static void Bewaar()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Pad)!);
            File.WriteAllText(Pad, $"Akkoord met de voorwaarden op {DateTime.Now:dd.MM.yyyy HH:mm}, versie {Teksten.Versie}.");
        }
        catch (Exception fout) when (fout is IOException or UnauthorizedAccessException)
        {
            // Niet kunnen onthouden is geen reden om te stoppen: de vraag komt de volgende keer gewoon terug.
        }
    }
}
