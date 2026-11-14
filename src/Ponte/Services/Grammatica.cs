using Ponte.Data;

namespace Ponte.Services;

/// <summary>
/// Le scelte da proporre nelle carte di grammatica tedesca.
/// </summary>
public static class Grammatica
{
    private static readonly string[] Determinativi = ["der", "die", "das", "den", "dem", "des"];
    private static readonly string[] Indeterminativi = ["ein", "eine", "einen", "einem", "einer", "eines"];
    private static readonly string[] Negativi = ["kein", "keine", "keinen", "keinem", "keiner", "keines"];
    private static readonly string[] Contrazioni = ["am", "im", "ans", "ins", "beim", "vom", "zum", "zur"];
    private static readonly string[] Generi = ["der", "die", "das"];
    private static readonly string[] GeneriFrancesi = ["le", "la"];

    /// <summary>
    /// Le alternative per una carta: quelle scritte nel mazzo (verbi) in ordine alfabetico,
    /// altrimenti quelle della famiglia di articoli della risposta.
    /// </summary>
    public static IReadOnlyList<string> Opzioni(Carta carta, string risposta) =>
        carta.Opzioni is { Length: > 0 } scritte
            ? scritte.Split('|').Distinct().Order(StringComparer.Create(new System.Globalization.CultureInfo("de-DE"), true)).ToList()
            : carta is { Tipo: TipoCarta.Genere, Lingua: "fr" }
                ? Maiuscola(GeneriFrancesi, risposta)
                : Opzioni(carta.Tipo, risposta);

    /// <summary>
    /// Le alternative tra cui scegliere, della stessa famiglia della risposta giusta,
    /// con la maiuscola se la risposta è a inizio frase.
    /// </summary>
    public static IReadOnlyList<string> Opzioni(TipoCarta tipo, string risposta)
    {
        var r = risposta.ToLowerInvariant();
        var famiglia = tipo == TipoCarta.Genere ? Generi
            : new[] { Determinativi, Indeterminativi, Negativi, Contrazioni }.FirstOrDefault(f => f.Contains(r))
              ?? [r];

        return Maiuscola(famiglia, risposta);
    }

    private static IReadOnlyList<string> Maiuscola(IReadOnlyList<string> famiglia, string risposta) =>
        char.IsUpper(risposta[0])
            ? famiglia.Select(o => char.ToUpperInvariant(o[0]) + o[1..]).ToList()
            : famiglia;
}
