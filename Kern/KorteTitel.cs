using System.Text.RegularExpressions;

namespace StaatsbladExtractor.Kern;

/// <summary>Maakt van een lange Staatsblad-titel een korte bestandsnaam.</summary>
public static class KorteTitel
{
    private const int MaxLengte = 80;

    private static readonly string[] Maanden =
    {
        "januari|janvier", "februari|fevrier", "maart|mars", "april|avril", "mei|mai", "juni|juin", "juli|juillet",
        "augustus|aout", "september|septembre", "oktober|octobre", "november|novembre", "december|decembre"
    };

    private static readonly (string Lang, string Kort)[] Afkortingen =
    {
        ("Koninklijk besluit", "KB"), ("Ministerieel besluit", "MB"),
        ("Besluit van de Vlaamse Regering", "BVR"), ("Arrêté royal", "AR"), ("Arrêté ministériel", "AM")
    };

    public static string Maak(Akte akte)
    {
        string titel = akte.Titel;
        string datum = "";
        var m = Regex.Match(titel, @"^(\d{1,2})(?:er)?\s+(\p{L}+)\s+(\d{4})\s*\.?\s*[-−–—]\s*");
        if (m.Success)
        {
            string maand = TitelZoeker.ZonderAccenten(m.Groups[2].Value);
            int nr = Array.FindIndex(Maanden, x => x.Split('|').Contains(maand)) + 1;
            if (nr > 0)
            {
                datum = $"{m.Groups[3].Value}-{nr:00}-{int.Parse(m.Groups[1].Value):00} ";
                titel = titel[m.Length..];
            }
        }

        foreach (var (lang, kort) in Afkortingen)
            if (titel.StartsWith(lang, StringComparison.OrdinalIgnoreCase))
            {
                titel = kort + titel[lang.Length..];
                break;
            }

        // Binnen de titel ook afkorten, zodat het onderscheidende deel in de bestandsnaam past.
        titel = Regex.Replace(titel, @"\bwaarbij algemeen verbindend wordt verklaard de collectieve arbeidsovereenkomst van (.+?), gesloten in het ",
            "- cao van $1, ", RegexOptions.IgnoreCase);
        titel = Regex.Replace(titel, @"\bParitair Comité\b", "PC", RegexOptions.IgnoreCase);
        titel = Regex.Replace(titel, @"\bParitair Subcomité\b", "PSC", RegexOptions.IgnoreCase);
        titel = Regex.Replace(titel, @"\bkoninklijk besluit\b", "KB", RegexOptions.IgnoreCase);
        titel = Regex.Replace(titel, @"\bministerieel besluit\b", "MB", RegexOptions.IgnoreCase);

        // De eerste koppeling ("betreffende de", "tot" ...) wordt een streepje; de rest blijft gewone tekst.
        if (!titel.Contains(" - ")) titel = new Regex(@"\s+(betreffende|houdende|tot|waarbij|inzake)\s+(de |het |een )?", RegexOptions.IgnoreCase).Replace(titel, " - ", 1);

        titel = Regex.Replace(titel, @"(?<=\w)/(?=\w)", "-");
        titel = Regex.Replace(titel, @"[\\/:*?""<>|″“”«»\x00-\x1f]", " ");
        titel = Regex.Replace(titel, @"\s+", " ").Trim();
        if (titel.Length > MaxLengte)
        {
            int spatie = titel.LastIndexOf(' ', MaxLengte);
            titel = titel[..(spatie > 30 ? spatie : MaxLengte)];
            titel = Regex.Replace(titel, @"(\s+(de|het|een|van|in|op|en|of|tot|voor|met|te|ter|bij|aan|door|du|de|la|le|les|des|et|à|l’\w*))+$", "", RegexOptions.IgnoreCase);
        }
        titel = titel.Trim(' ', '.', ',', '-', '—', '–', ';');
        return datum + (titel.Length > 0 ? titel : "Akte " + akte.Numac);
    }

    /// <summary>Voegt het nummer toe als een andere akte uit dezelfde pdf dezelfde korte titel zou krijgen.</summary>
    public static string MaakUniek(Akte akte, IEnumerable<Akte> alle)
    {
        string naam = Maak(akte);
        bool dubbel = alle.Any(a => a != akte && string.Equals(Maak(a), naam, StringComparison.OrdinalIgnoreCase));
        if (!dubbel) return naam;
        return $"{naam} ({(akte.Numac != "" ? akte.Numac : "blz " + akte.EerstePagina)})";
    }
}
