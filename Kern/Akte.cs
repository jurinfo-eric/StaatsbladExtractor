namespace StaatsbladExtractor.Kern;

/// <summary>Eén akte uit het Staatsblad (wet, besluit, omzendbrief, bericht ...), met haar plaats in de pdf.</summary>
public sealed class Akte
{
    /// <summary>Numac-nummer, bv. 2006000184. Leeg als de pdf geen nummers draagt.</summary>
    public string Numac { get; init; } = "";

    /// <summary>De titels in alle talen waarin de akte verschijnt; de Nederlandse eerst als die er is.</summary>
    public List<string> Titels { get; } = new();

    /// <summary>Staat vooraan in de titel als die in de pdf enkel als afbeelding bestaat.</summary>
    public const string ZonderTitel = "[Titel niet leesbaar]";

    public string Titel => Titels.Count > 0 ? Titels[0] : ZonderTitel;

    /// <summary>Paginanummers in de pdf, vanaf 1.</summary>
    public int EerstePagina { get; init; }
    public int LaatstePagina { get; set; }

    /// <summary>Alles boven deze hoogte op de eerste pagina hoort bij de vorige akte.</summary>
    public double BovenGrens { get; init; }

    /// <summary>Alles onder deze hoogte op de laatste pagina hoort bij de volgende akte (0 = tot onderaan).</summary>
    public double OnderGrens { get; set; }

    /// <summary>Bladzijden zoals gedrukt in het Staatsblad (0 = onbekend).</summary>
    public int EersteBladzijde { get; init; }
    public int LaatsteBladzijde { get; set; }

    public string Bladzijden => EersteBladzijde == 0 ? "-"
        : EersteBladzijde == LaatsteBladzijde || LaatsteBladzijde == 0 ? $"{EersteBladzijde}"
        : $"{EersteBladzijde}-{LaatsteBladzijde}";
}
