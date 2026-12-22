using System.Globalization;
using System.Text;

namespace StaatsbladExtractor.Kern;

/// <summary>
/// Haalt de tekst van naburige akten uit de inhoud van een pdf-pagina. Afdekken alleen volstaat niet:
/// verborgen tekst zou nog altijd gekopieerd en doorzocht kunnen worden.
/// </summary>
/// <remarks>
/// De inhoud wordt byte per byte overgenomen; enkel de opdrachten die tekst tonen buiten de bewaarde
/// zones vallen weg. Daardoor blijven lettertypes, tekens en afbeeldingen ongewijzigd.
/// </remarks>
public static class InhoudFilter
{
    private readonly record struct Matrix(double A, double B, double C, double D, double E, double F)
    {
        public static readonly Matrix Eenheid = new(1, 0, 0, 1, 0, 0);

        public static Matrix operator *(Matrix m, Matrix n) => new(
            m.A * n.A + m.B * n.C, m.A * n.B + m.B * n.D,
            m.C * n.A + m.D * n.C, m.C * n.B + m.D * n.D,
            m.E * n.A + m.F * n.C + n.E, m.E * n.B + m.F * n.D + n.F);
    }

    /// <param name="inhoud">De uitgepakte inhoud van de pagina.</param>
    /// <param name="bewaar">Zegt voor een hoogte op de pagina of de tekst daar moet blijven.</param>
    public static byte[] Filter(byte[] inhoud, Func<double, bool> bewaar)
    {
        using var uit = new MemoryStream(inhoud.Length);
        var getallen = new List<double>();
        var stapel = new Stack<(Matrix Ctm, double Regelafstand)>();
        var ctm = Matrix.Eenheid;
        var tekst = Matrix.Eenheid;
        double regelafstand = 0;
        int i = 0, begin = 0; // begin = waar de operanden van de huidige opdracht starten

        while (i < inhoud.Length)
        {
            byte c = inhoud[i];
            if (IsWit(c)) { i++; continue; }
            if (c == '%') { while (i < inhoud.Length && inhoud[i] is not ((byte)'\n' or (byte)'\r')) i++; continue; }
            if (c == '(') { i = NaTekst(inhoud, i); continue; }
            if (c == '<')
            {
                if (i + 1 < inhoud.Length && inhoud[i + 1] == '<') { i += 2; continue; }
                while (i < inhoud.Length && inhoud[i] != '>') i++;
                i++;
                continue;
            }
            if (c is (byte)'>' or (byte)'[' or (byte)']' or (byte)'{' or (byte)'}' or (byte)')') { i++; continue; }
            if (c == '/')
            {
                i++;
                while (i < inhoud.Length && !IsWit(inhoud[i]) && !IsScheiding(inhoud[i])) i++;
                continue;
            }

            int start = i;
            while (i < inhoud.Length && !IsWit(inhoud[i]) && !IsScheiding(inhoud[i])) i++;
            string woord = Encoding.ASCII.GetString(inhoud, start, i - start);
            if (double.TryParse(woord, NumberStyles.Float, CultureInfo.InvariantCulture, out double getal))
            {
                getallen.Add(getal);
                continue;
            }
            if (woord is "true" or "false" or "null") continue;

            // Vanaf hier is het woord een opdracht.
            double G(int vanAchter) => getallen.Count >= vanAchter ? getallen[^vanAchter] : 0;
            bool weg = false;
            string vervanging = "";
            switch (woord)
            {
                case "q": stapel.Push((ctm, regelafstand)); break;
                case "Q": if (stapel.Count > 0) (ctm, regelafstand) = stapel.Pop(); break;
                case "cm": ctm = new Matrix(G(6), G(5), G(4), G(3), G(2), G(1)) * ctm; break;
                case "BT": tekst = Matrix.Eenheid; break;
                case "Tm": tekst = new Matrix(G(6), G(5), G(4), G(3), G(2), G(1)); break;
                case "TL": regelafstand = G(1); break;
                case "Td": Verplaats(G(2), G(1)); break;
                case "TD": regelafstand = -G(1); Verplaats(G(2), G(1)); break;
                case "T*": Verplaats(0, -regelafstand); break;
                case "Tj" or "TJ":
                    weg = !Zichtbaar();
                    break;
                case "'":
                    Verplaats(0, -regelafstand);
                    if (!Zichtbaar()) { weg = true; vervanging = " T* "; }
                    break;
                case "\"":
                    Verplaats(0, -regelafstand);
                    if (!Zichtbaar())
                    {
                        weg = true;
                        vervanging = string.Create(CultureInfo.InvariantCulture, $" {G(2)} Tw {G(1)} Tc T* ");
                    }
                    break;
                case "ID": i = NaAfbeelding(inhoud, i); break;
            }

            if (weg)
            {
                uit.WriteByte((byte)' ');
                uit.Write(Encoding.ASCII.GetBytes(vervanging));
            }
            else uit.Write(inhoud, begin, i - begin);
            begin = i;
            getallen.Clear();
        }
        uit.Write(inhoud, begin, inhoud.Length - begin);
        return uit.ToArray();

        void Verplaats(double x, double y) => tekst = new Matrix(1, 0, 0, 1, x, y) * tekst;
        bool Zichtbaar() => bewaar((tekst * ctm).F);
    }

    private static int NaTekst(byte[] b, int i)
    {
        int diepte = 0;
        for (; i < b.Length; i++)
        {
            if (b[i] == '\\') i++;
            else if (b[i] == '(') diepte++;
            else if (b[i] == ')' && --diepte == 0) return i + 1;
        }
        return b.Length;
    }

    private static int NaAfbeelding(byte[] b, int i)
    {
        for (i++; i + 2 < b.Length; i++)
            if (IsWit(b[i]) && b[i + 1] == 'E' && b[i + 2] == 'I' && (i + 3 == b.Length || IsWit(b[i + 3]))) return i + 3;
        return b.Length;
    }

    private static bool IsWit(byte c) => c is 0 or 9 or 10 or 12 or 13 or 32;

    private static bool IsScheiding(byte c) =>
        c is (byte)'(' or (byte)')' or (byte)'<' or (byte)'>' or (byte)'[' or (byte)']' or (byte)'{' or (byte)'}' or (byte)'/' or (byte)'%';
}
