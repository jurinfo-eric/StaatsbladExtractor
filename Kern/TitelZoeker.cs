using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace StaatsbladExtractor.Kern;

/// <summary>Zoekt de akte die het best past bij de titel die de gebruiker intikt.</summary>
public static class TitelZoeker
{
    public sealed record Treffer(Akte Akte, double Score);

    /// <summary>Vanaf deze score mag een akte vanzelf worden voorgesteld.</summary>
    public const double Drempel = 0.6;

    private static readonly HashSet<string> Vulwoorden = new(
        "de het een van in op en of tot voor met te ter ten der des bij aan door dat die is la le les l d du des et ou au aux en a un une pour par der die das und".Split(' '));

    public static List<Treffer> Zoek(IReadOnlyList<Akte> akten, string vraag)
    {
        // "bl. 20687" uit de inhoudstafel wijst de bladzijde aan en hoort niet bij de titel.
        int bladzijde = 0;
        var paginaVerwijzing = Regex.Match(vraag, @"\b(?:blz|bl|p|S)\.\s*(\d+)\s*\.?\s*$");
        if (paginaVerwijzing.Success)
        {
            bladzijde = int.Parse(paginaVerwijzing.Groups[1].Value);
            vraag = vraag[..paginaVerwijzing.Index];
        }

        string cijfers = new(vraag.Where(char.IsDigit).ToArray());
        var opNummer = akten.Where(a => a.Numac != "" && vraag.Trim() == cijfers && a.Numac == cijfers).ToList();
        if (opNummer.Count > 0) return opNummer.Select(a => new Treffer(a, 1)).ToList();

        var woorden = Woorden(vraag);
        if (woorden.Count == 0)
            return akten.Select(a => new Treffer(a, bladzijde > 0 && a.EersteBladzijde == bladzijde ? 1 : 0))
                        .Where(t => bladzijde == 0 || t.Score > 0).ToList();

        var titels = akten.SelectMany(a => a.Titels.Select(t => (Akte: a, Woorden: Woorden(t).ToHashSet(), Plat: Plat(t)))).ToList();

        // Een woord dat in weinig titels staat, zegt meer dan een woord dat overal staat.
        var gewicht = woorden.Distinct().ToDictionary(w => w,
            w => (Vulwoorden.Contains(w) ? 0.1 : 1) * Math.Log(2 + (double)titels.Count / (1 + titels.Count(t => Bevat(t.Woorden, t.Plat, w)))));
        double totaal = gewicht.Values.Sum();
        string platteVraag = Plat(vraag);

        return titels
            .Select(t =>
            {
                double score = gewicht.Where(g => Bevat(t.Woorden, t.Plat, g.Key)).Sum(g => g.Value) / totaal;
                if (t.Plat.Contains(platteVraag)) score += 0.2;
                // Zelfde woorden, maar de titel is veel langer: iets minder goede treffer.
                score -= 0.05 * (1 - Math.Min(1, (double)platteVraag.Length / Math.Max(1, t.Plat.Length)));
                if (bladzijde > 0 && t.Akte.EersteBladzijde == bladzijde)
                    score = t.Akte.Titel.StartsWith(Akte.ZonderTitel) ? 0.9 : score + 0.3;
                return new Treffer(t.Akte, score);
            })
            .GroupBy(t => t.Akte)
            .Select(g => g.MaxBy(t => t.Score)!)
            .Where(t => t.Score > 0.25)
            .OrderByDescending(t => t.Score).ThenBy(t => t.Akte.EerstePagina)
            .ToList();
    }

    private static bool Bevat(HashSet<string> woorden, string plat, string w) =>
        woorden.Contains(w) || (w.Length >= 5 && plat.Contains(w));

    private static List<string> Woorden(string tekst) =>
        Regex.Matches(ZonderAccenten(tekst), @"[a-z0-9]+").Select(m => m.Value).ToList();

    private static string Plat(string tekst) => Regex.Replace(ZonderAccenten(tekst), @"[^a-z0-9]", "");

    internal static string ZonderAccenten(string tekst)
    {
        var sb = new StringBuilder();
        foreach (char c in tekst.Normalize(NormalizationForm.FormKD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(char.ToLowerInvariant(c));
        return sb.Replace("œ", "oe").Replace("æ", "ae").ToString();
    }
}
