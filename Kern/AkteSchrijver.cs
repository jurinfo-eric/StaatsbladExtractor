using System.Globalization;
using System.Text;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace StaatsbladExtractor.Kern;

/// <summary>Bewaart één akte als nieuwe pdf, met de oorspronkelijke opmaak en zonder de naburige akten.</summary>
public static class AkteSchrijver
{
    /// <summary>De kopregel "BELGISCH STAATSBLAD — datum" beslaat het bovenste deel van elke pagina.</summary>
    private const double KopregelHoogte = 50;

    public static void Bewaar(string bronPad, Akte akte, string doelPad)
    {
        if (string.Equals(Path.GetFullPath(bronPad), Path.GetFullPath(doelPad), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Kies een andere naam: u kunt de oorspronkelijke pdf niet overschrijven.");

        using var bron = PdfReader.Open(bronPad, PdfDocumentOpenMode.Import);
        using var doel = new PdfDocument();
        doel.Info.Title = akte.Titel;
        doel.Info.Subject = "Uittreksel uit " + Path.GetFileName(bronPad);

        for (int n = akte.EerstePagina; n <= akte.LaatstePagina; n++)
        {
            double boven = n == akte.EerstePagina ? akte.BovenGrens : double.MaxValue;
            double onder = n == akte.LaatstePagina ? akte.OnderGrens : 0;
            FilterKoppelingen(bron.Pages[n - 1], y => y < boven && y > onder);
            var pagina = doel.AddPage(bron.Pages[n - 1]);
            if (boven < double.MaxValue || onder > 0) Snij(doel, pagina, boven, onder);
        }

        // Eerst naar een tijdelijk bestand, zodat een fout onderweg geen half bestand achterlaat.
        string tijdelijk = doelPad + ".tmp";
        try
        {
            doel.Save(tijdelijk);
            File.Move(tijdelijk, doelPad, overwrite: true);
        }
        finally
        {
            File.Delete(tijdelijk);
        }
    }

    /// <summary>
    /// Laat enkel de koppelingen naar websites binnen de akte staan. Een koppeling naar een andere pagina
    /// (zoals de kopregel naar de inhoudstafel) zou anders het volledige Staatsblad onzichtbaar meenemen.
    /// </summary>
    private static void FilterKoppelingen(PdfPage bron, Func<double, bool> binnenAkte)
    {
        var alle = bron.Elements.GetArray("/Annots");
        bron.Elements.Remove("/Annots");
        bron.Elements.Remove("/B");
        if (alle == null) return;

        var behouden = new PdfArray(bron.Owner);
        for (int i = 0; i < alle.Elements.Count; i++)
        {
            var koppeling = alle.Elements.GetDictionary(i);
            var actie = koppeling?.Elements.GetDictionary("/A");
            if (koppeling == null || actie == null || actie.Elements.GetName("/S") != "/URI") continue;
            var vak = koppeling.Elements.GetRectangle("/Rect");
            if (!binnenAkte((vak.Y1 + vak.Y2) / 2)) continue;
            koppeling.Elements.Remove("/P");
            koppeling.Elements.Remove("/Parent");
            behouden.Elements.Add(alle.Elements[i]);
        }
        if (behouden.Elements.Count > 0) bron.Elements["/Annots"] = behouden;
    }

    private static void Snij(PdfDocument doel, PdfPage pagina, double boven, double onder)
    {
        var vak = pagina.MediaBox;
        double kop = vak.Y2 - KopregelHoogte;
        bool Bewaren(double y) => y >= kop || (y < boven && y > onder);

        using var alles = new MemoryStream();
        foreach (var deel in pagina.Contents)
        {
            alles.Write(deel.Stream.UnfilteredValue);
            alles.WriteByte((byte)'\n');
        }
        byte[] inhoud = InhoudFilter.Filter(alles.ToArray(), Bewaren);

        double top = Math.Min(boven, kop);
        string knip = string.Create(CultureInfo.InvariantCulture,
            $"q {vak.X1:F2} {kop:F2} {vak.Width:F2} {KopregelHoogte:F2} re {vak.X1:F2} {onder:F2} {vak.Width:F2} {top - onder:F2} re W n\n");

        var nieuw = new PdfDictionary(doel);
        nieuw.CreateStream(Encoding.ASCII.GetBytes(knip).Concat(inhoud).Concat("\nQ\n"u8.ToArray()).ToArray());
        doel.Internals.AddObject(nieuw);
        pagina.Elements["/Contents"] = nieuw.Reference;
    }
}
