using System.Text;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace StaatsbladExtractor.Kern;

/// <summary>Leest een Staatsblad-pdf en bepaalt waar elke akte begint en eindigt.</summary>
/// <remarks>
/// Boven elke akte staat een nummer tussen vierkante haken, bv. [C − 2006/00184]. De vertalingen van een
/// akte dragen hetzelfde nummer. Zonder zulke nummers valt de lezer terug op vette titels met een datum.
/// </remarks>
public sealed partial class StaatsbladLezer
{
    private sealed record Regel(double Y, double Grootte, bool Vet, List<Word> Woorden)
    {
        public string Tekst { get; } = TekstVan(Woorden);
        public double Boven => Y + Grootte * 0.8;
        public double Onder => Y - Grootte * 0.25;
    }

    private sealed class Pagina
    {
        public int Nummer;
        public int Bladzijde;
        public double Breedte;
        public double Hoogte;
        public List<Regel> Regels = new();
    }

    private sealed record Begin(int Pagina, double BlokBoven, double AkteBoven, string Numac, string Titel, bool Vertaling, bool IsAkte);

    [GeneratedRegex(@"\[\s*(?:[A-Z]+\s*[-−–—]\s*)?(\d{4}|\d{2})\s*/\s*(\d{4,6})\s*\]")]
    private static partial Regex NumacPatroon();

    [GeneratedRegex(@"^[NFD]\.\s*\d{2,4}\s*[-−–—]\s*\d+")]
    private static partial Regex VolgnummerPatroon();

    [GeneratedRegex(@"^\W*(VERTALING|TRADUCTION|[UÜ¨ ]*BERSETZUNG)\W*$", RegexOptions.IgnoreCase)]
    private static partial Regex VertalingPatroon();

    [GeneratedRegex(@"^\d{1,2}(?:er)?\s+(?:JANUARI|FEBRUARI|MAART|APRIL|MEI|JUNI|JULI|AUGUSTUS|SEPTEMBER|OKTOBER|NOVEMBER|DECEMBER|JANVIER|F[EÉ]VRIER|MARS|AVRIL|MAI|JUIN|JUILLET|AO[UÛ]T|SEPTEMBRE|OCTOBRE|NOVEMBRE|D[EÉ]CEMBRE)\s+\d{4}\s*\.?\s*[-−–—]", RegexOptions.IgnoreCase)]
    private static partial Regex DatumTitelPatroon();

    [GeneratedRegex(@"^(WETTEN, DECRETEN|LOIS, DECRETS|GEMEENSCHAPS- EN GEWEST|ANDERE BESLUITEN|AUTRES ARRETES|OFFICI[EË]LE BERICHTEN|AVIS OFFICIELS|STUDIEBEURZEN|BOURSES D.ETUDES|WETTELIJKE BEKENDMAKINGEN|PUBLICATIONS LEGALES)")]
    private static partial Regex RubriekPatroon();

    /// <summary>Hier beginnen de losse berichten achteraan; die horen niet bij de laatste akte.</summary>
    [GeneratedRegex(@"^(VERSCHILLENDE BERICHTEN|AVIS DIVERS|AANKONDIGINGEN|ANNONCES)", RegexOptions.IgnoreCase)]
    private static partial Regex SlotrubriekPatroon();

    [GeneratedRegex(@"BELGISCH\s+STAATSBLAD|MONITEUR\s+BELGE", RegexOptions.IgnoreCase)]
    private static partial Regex KopregelPatroon();

    [GeneratedRegex(@"\b(bl|blz|p|S)\.\s*\d+\s*\.?\s*$")]
    private static partial Regex InhoudstafelPatroon();

    /// <summary>Gooit <see cref="InvalidDataException"/> als de pdf geen leesbare tekst bevat.</summary>
    public static List<Akte> Lees(string pad, IProgress<int>? voortgang = null)
    {
        var paginas = new List<Pagina>();
        using (var document = PdfDocument.Open(pad))
        {
            for (int n = 1; n <= document.NumberOfPages; n++)
            {
                paginas.Add(LeesPagina(document.GetPage(n)));
                voortgang?.Report(n * 100 / document.NumberOfPages);
            }
        }

        if (paginas.All(p => p.Regels.Count == 0))
            throw new InvalidDataException("Deze pdf bevat geen leesbare tekst. Waarschijnlijk is het een scan (een foto van de pagina's).");

        var beginpunten = paginas.SelectMany(ZoekNummers).ToList();
        if (!beginpunten.Any(b => b.IsAkte))
            beginpunten = paginas.SelectMany(ZoekDatumtitels).ToList();
        return MaakAkten(beginpunten, paginas);
    }

    private static Pagina LeesPagina(Page page)
    {
        var pagina = new Pagina { Nummer = page.Number, Breedte = page.Width, Hoogte = page.Height };
        var groepen = new List<(double Y, List<Word> Woorden)>();
        foreach (var woord in page.GetWords().Where(w => w.Letters.Count > 0).OrderByDescending(Basislijn))
        {
            double y = Basislijn(woord);
            if (groepen.Count > 0 && groepen[^1].Y - y < 2)
                groepen[^1].Woorden.Add(woord);
            else
                groepen.Add((y, new List<Word> { woord }));
        }

        foreach (var (y, woorden) in groepen)
        {
            woorden.Sort((a, b) => a.BoundingBox.Left.CompareTo(b.BoundingBox.Left));
            var regel = MaakRegel(y, woorden);
            if (y > page.Height * 0.88 && KopregelPatroon().IsMatch(regel.Tekst))
            {
                var nummer = woorden.Select(w => w.Text).FirstOrDefault(t => Regex.IsMatch(t, @"^\d{1,6}$"));
                if (nummer != null) pagina.Bladzijde = int.Parse(nummer);
                pagina.Regels.Clear(); // wat boven de kopregel staat, is geen inhoud
                continue;
            }
            pagina.Regels.Add(regel);
        }
        return pagina;
    }

    /// <summary>Voegt woorden samen en vervangt drukkersligaturen (ﬁ, ﬂ ...) door gewone letters.</summary>
    private static string TekstVan(IEnumerable<Word> woorden) => string.Join(" ", woorden.Select(w => w.Text))
        .Replace("ﬃ", "ffi").Replace("ﬄ", "ffl").Replace("ﬁ", "fi").Replace("ﬂ", "fl").Replace("ﬀ", "ff");

    private static double Basislijn(Word woord) => woord.Letters[0].StartBaseLine.Y;

    private static Regel MaakRegel(double y, List<Word> woorden)
    {
        var letters = woorden.SelectMany(w => w.Letters).Where(l => char.IsLetterOrDigit(l.Value.FirstOrDefault())).ToList();
        int vet = letters.Count(IsVet);
        double grootte = woorden.Max(w => w.Letters.Max(l => l.PointSize));
        return new Regel(y, grootte, letters.Count > 0 && vet > letters.Count * 0.6, woorden);
    }

    private static bool IsVet(Letter letter)
    {
        string naam = letter.FontName ?? "";
        return naam.Contains("Bold", StringComparison.OrdinalIgnoreCase)
            || naam.Contains("Black", StringComparison.OrdinalIgnoreCase)
            || naam.Contains("Demi", StringComparison.OrdinalIgnoreCase);
    }

    private static bool InHoofdletters(string tekst)
    {
        var letters = tekst.Where(char.IsLetter).ToList();
        return letters.Count > 2 && letters.Count(char.IsUpper) >= letters.Count * 0.9;
    }

    private static bool IsRubriek(Regel r) =>
        (r.Vet && r.Grootte >= 10 && InHoofdletters(r.Tekst)) || IsSierteken(r);

    private static bool IsSierteken(Regel r) => r.Grootte > 12 && r.Tekst.Trim() == "*";

    private static bool IsInstelling(Regel r) =>
        (r.Vet && InHoofdletters(r.Tekst)) || VertalingPatroon().IsMatch(r.Tekst) || VolgnummerPatroon().IsMatch(r.Tekst)
        || Regex.IsMatch(r.Tekst, @"^(Departement|Département|Afdeling|Administratie|Administration|Direction)\b(?!.*\.$)");

    /// <summary>
    /// Een vette regel in kleine letters, zoals "Welzijn, Volksgezondheid en Gezin", hoort bij het opschrift
    /// als vlak erboven de naam van een instelling in hoofdletters staat.
    /// </summary>
    private static bool IsOnderdeelVanInstelling(List<Regel> regels, int index, int gebruiktTot)
    {
        for (int i = index; i > gebruiktTot && i > index - 4; i--)
        {
            if (!regels[i].Vet || IsRubriek(regels[i])) return false;
            if (InHoofdletters(regels[i].Tekst)) return true;
            if (i > 0 && regels[i - 1].Y - regels[i].Y > 25) return false;
        }
        return false;
    }

    private static IEnumerable<Begin> ZoekNummers(Pagina pagina)
    {
        var regels = pagina.Regels;
        int gebruiktTot = -1;
        for (int i = 0; i < regels.Count; i++)
        {
            var treffers = NumacPatroon().Matches(regels[i].Tekst);
            // Enkel een losse kopregel telt; een verwijzing midden in een zin niet.
            string rest = NumacPatroon().Replace(regels[i].Tekst, "");
            rest = Regex.Replace(rest, @"[NFD]\.\s*\d{2,4}\s*[-−–—]\s*\d+", "").Trim();
            if (treffers.Count > 0 && rest.Length == 0)
            {
                bool tweeKolommen = treffers.Count > 1;
                var (titel, einde) = LeesTitel(pagina, i + 1, tweeKolommen);
                yield return MaakBegin(pagina, i, gebruiktTot, Numac(treffers[0]), titel);
                gebruiktTot = einde;
                i = Math.Max(i, einde);
            }
            else if (regels[i].Vet && regels[i].Grootte >= 11 && RubriekPatroon().IsMatch(regels[i].Tekst))
            {
                yield return new Begin(pagina.Nummer, regels[i].Boven, regels[i].Boven, "", "", false, false);
            }
            else if (regels[i].Vet && regels[i].Grootte >= 11 && SlotrubriekPatroon().IsMatch(regels[i].Tekst))
            {
                // Bij de losse berichten lopen de kolommen door elkaar: bovenaan telt de hele pagina als nieuw.
                double boven = regels[i].Y > pagina.Hoogte * 0.85 ? double.MaxValue : regels[i].Boven;
                yield return new Begin(pagina.Nummer, boven, boven, "", "", false, false);
            }
        }
    }

    private static IEnumerable<Begin> ZoekDatumtitels(Pagina pagina)
    {
        int gebruiktTot = -1;
        for (int i = 0; i < pagina.Regels.Count; i++)
        {
            var regel = pagina.Regels[i];
            if (!regel.Vet || !DatumTitelPatroon().IsMatch(regel.Tekst)) continue;
            bool tweeKolommen = Regex.Matches(regel.Tekst, @"\d{1,2}(?:er)?\s+\p{Lu}{3,9}\s+\d{4}\s*\.?\s*[-−–—]").Count > 1;
            var (titel, einde) = LeesTitel(pagina, i, tweeKolommen);
            if (InhoudstafelPatroon().IsMatch(titel)) continue;
            yield return MaakBegin(pagina, i, gebruiktTot, "", titel);
            gebruiktTot = einde;
            i = Math.Max(i, einde);
        }
    }

    /// <summary>Zoekt vanaf de nummerregel naar boven waar het opschrift van de akte begint.</summary>
    private static Begin MaakBegin(Pagina pagina, int index, int gebruiktTot, string numac, string titel)
    {
        var regels = pagina.Regels;
        int akte = index;
        bool vertaling = false;
        while (akte - 1 > gebruiktTot && !IsRubriek(regels[akte - 1]) && regels[akte - 1].Y - regels[akte].Y < 45
               && (IsInstelling(regels[akte - 1]) || IsOnderdeelVanInstelling(regels, akte - 1, gebruiktTot)))
        {
            akte--;
            vertaling |= VertalingPatroon().IsMatch(regels[akte].Tekst);
        }
        // Het sierteken tussen twee akten is de zekerste grens: alles eronder hoort bij deze akte.
        for (int i = akte - 1; i > gebruiktTot && i >= index - 10; i--)
        {
            if (!IsSierteken(regels[i])) continue;
            akte = i + 1;
            break;
        }
        int blok = akte;
        while (blok - 1 > gebruiktTot && IsRubriek(regels[blok - 1])) blok--;

        // De grens ligt halverwege de witruimte tussen de vorige akte en dit blok.
        double blokBoven = blok > 0 ? (regels[blok - 1].Onder + regels[blok].Boven) / 2 : double.MaxValue;
        double akteBoven = akte > 0
            ? Math.Min(regels[akte].Boven + 4, (regels[akte - 1].Onder + regels[akte].Boven) / 2)
            : double.MaxValue;
        if (titel.Length == 0)
            titel = Akte.ZonderTitel + " " + string.Join(" ", regels.Skip(akte).Take(index - akte).Select(r => r.Tekst));
        return new Begin(pagina.Nummer, blokBoven, akteBoven, numac, titel, vertaling, true);
    }

    private static (string Titel, int LaatsteRegel) LeesTitel(Pagina pagina, int start, bool tweeKolommen)
    {
        double midden = pagina.Breedte / 2;
        var links = new List<string>();
        var rechts = new List<string>();
        int i = start;
        double vorigeY = 0;
        bool vetteTitel = start < pagina.Regels.Count && pagina.Regels[start].Vet;
        for (; i < pagina.Regels.Count && i - start < 25; i++)
        {
            var r = pagina.Regels[i];
            if (i > start && vorigeY - r.Y > 20) break;
            if (vetteTitel ? !r.Vet : i - start >= 4) break;
            vorigeY = r.Y;
            if (tweeKolommen)
            {
                Voeg(links, r.Woorden.Where(w => w.BoundingBox.Centroid.X < midden));
                Voeg(rechts, r.Woorden.Where(w => w.BoundingBox.Centroid.X >= midden));
            }
            else Voeg(links, r.Woorden);
        }
        string titel = Samenvoegen(links);
        if (rechts.Count > 0) titel += "\n" + Samenvoegen(rechts);
        return (titel, i - 1);

        static void Voeg(List<string> doel, IEnumerable<Word> woorden)
        {
            string t = TekstVan(woorden);
            if (t.Length > 0) doel.Add(t);
        }
    }

    /// <summary>Plakt titelregels aan elkaar en herstelt woorden die op het regeleinde gesplitst zijn.</summary>
    private static string Samenvoegen(List<string> regels)
    {
        var sb = new StringBuilder();
        foreach (string regel in regels)
        {
            bool gesplitst = sb.Length > 1 && sb[^1] == '-' && char.IsLetter(sb[^2]) && char.IsLower(regel[0])
                             && !Regex.IsMatch(regel, @"^(en|of|et|ou|und|oder)\b");
            if (gesplitst) sb.Length--;
            else if (sb.Length > 0) sb.Append(' ');
            sb.Append(regel);
        }
        return Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
    }

    private static string Numac(Match m)
    {
        string jaar = m.Groups[1].Value;
        if (jaar.Length == 2) jaar = (int.Parse(jaar) > 50 ? "19" : "20") + jaar;
        return jaar + m.Groups[2].Value.PadLeft(6, '0');
    }

    private static List<Akte> MaakAkten(List<Begin> beginpunten, List<Pagina> paginas)
    {
        var akten = new List<Akte>();
        Akte? open = null;
        foreach (var b in beginpunten)
        {
            bool zelfdeAkte = open != null && b.IsAkte && (b.Vertaling || (b.Numac != "" && b.Numac == open.Numac));
            if (zelfdeAkte)
            {
                VoegTitelsToe(open!, b.Titel);
                continue;
            }
            if (open != null) Sluit(open, b.Pagina, b.BlokBoven, paginas);
            open = null;
            if (!b.IsAkte) continue;

            open = new Akte
            {
                Numac = b.Numac,
                EerstePagina = b.Pagina,
                BovenGrens = b.AkteBoven,
                EersteBladzijde = paginas[b.Pagina - 1].Bladzijde
            };
            VoegTitelsToe(open, b.Titel);
            akten.Add(open);
        }
        if (open != null) Sluit(open, paginas.Count + 1, double.MaxValue, paginas);

        foreach (var akte in akten)
        {
            int nl = akte.Titels.FindIndex(IsNederlands);
            if (nl > 0)
            {
                string titel = akte.Titels[nl];
                akte.Titels.RemoveAt(nl);
                akte.Titels.Insert(0, titel);
            }
        }
        return akten;
    }

    private static void VoegTitelsToe(Akte akte, string titels)
    {
        foreach (string t in titels.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            if (!akte.Titels.Contains(t)) akte.Titels.Add(t);
    }

    private static void Sluit(Akte akte, int volgendePagina, double volgendeBoven, List<Pagina> paginas)
    {
        // Staat er boven de volgende akte nog tekst op die pagina, dan loopt deze akte daar nog door.
        bool looptDoor = volgendePagina <= paginas.Count
            && (volgendePagina == akte.EerstePagina || paginas[volgendePagina - 1].Regels.Any(r => r.Y > volgendeBoven));
        akte.LaatstePagina = looptDoor ? volgendePagina : volgendePagina - 1;
        akte.OnderGrens = looptDoor ? volgendeBoven : 0;
        akte.LaatsteBladzijde = paginas[akte.LaatstePagina - 1].Bladzijde;
    }

    private static bool IsNederlands(string titel) => Regex.IsMatch(titel,
        @"\b(van|het|voor|tot|betreffende|houdende|omzendbrief|besluit|wet|decreet|ordonnantie|benoeming\w*|erkenning\w*|ontslag|personeel)\b",
        RegexOptions.IgnoreCase);
}
