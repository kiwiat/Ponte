using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Ponte.Data;

namespace Ponte.Services;

public enum EsitoRisposta { Esatta, Quasi, Sbagliata }

/// <summary>Una frase con una parola nascosta.</summary>
public record FraseBucata(string Prima, string Nascosta, string Dopo);

/// <summary>
/// Completamento: nasconde una parola della frase e confronta la risposta scritta.
/// </summary>
public static partial class Completamento
{
    [GeneratedRegex(@"[\p{L}\p{M}'’-]+")]
    private static partial Regex Parole();

    /// <summary>
    /// Nasconde la parola indicata nel mazzo ("cloze") oppure la più lunga della frase.
    /// </summary>
    public static FraseBucata Buca(Carta carta)
    {
        var tutte = Parole().Matches(carta.Testo).ToList();
        // La parola indicata nel mazzo può essere anche corta (articoli, "im", "am"…); se no, la più lunga.
        // Prima la parola con le stesse maiuscole: in "Der Mann gibt der Frau…" il cloze "der" è il secondo.
        var scelta = carta.Cloze is { Length: > 0 } cloze
            ? tutte.FirstOrDefault(m => m.Value == cloze)
              ?? tutte.FirstOrDefault(m => string.Equals(m.Value, cloze, StringComparison.OrdinalIgnoreCase))
            : null;
        // Gruppi di parole ("de la") o elisioni ("l'" in "l'eau"): si cerca il testo all'inizio di una parola.
        if (scelta is null && carta.Cloze is { Length: > 0 } gruppo && InizioDiParola(carta.Testo, gruppo) is { } inizio)
            return new FraseBucata(carta.Testo[..inizio], carta.Testo.Substring(inizio, gruppo.Length), carta.Testo[(inizio + gruppo.Length)..]);

        var parole = tutte.Where(m => m.Value.Length >= 3).ToList();
        if (scelta is null && parole.Count == 0) return new FraseBucata("", carta.Testo, "");
        scelta ??= parole.OrderByDescending(m => m.Value.Length).ThenBy(m => m.Index).First();

        return new FraseBucata(
            carta.Testo[..scelta.Index],
            scelta.Value,
            carta.Testo[(scelta.Index + scelta.Length)..]);
    }

    private static int? InizioDiParola(string testo, string gruppo)
    {
        foreach (var confronto in new[] { StringComparison.Ordinal, StringComparison.OrdinalIgnoreCase })
        {
            for (var i = testo.IndexOf(gruppo, confronto); i >= 0; i = testo.IndexOf(gruppo, i + 1, confronto))
                if (i == 0 || !char.IsLetter(testo[i - 1])) return i;
        }
        return null;
    }

    public static EsitoRisposta Confronta(string? risposta, string attesa)
    {
        var r = Pulisci(risposta);
        var a = Pulisci(attesa);
        if (r.Length == 0) return EsitoRisposta.Sbagliata;
        if (r == a) return EsitoRisposta.Esatta;
        if (Normalizza(r) == Normalizza(a) || Distanza(r, a) == 1 && a.Length >= 5) return EsitoRisposta.Quasi;
        return EsitoRisposta.Sbagliata;
    }

    private static string Pulisci(string? s) =>
        (s ?? "").Trim().Trim('.', ',', '!', '?', ';', ':', '"', '«', '»').Replace('’', '\'').ToLowerInvariant();

    /// <summary>Senza accenti né umlaut: ä/ae, ö/oe, ü/ue, ß/ss, é/e contano come uguali.</summary>
    public static string Normalizza(string s)
    {
        s = s.ToLowerInvariant().Replace("ß", "ss").Replace("ae", "a").Replace("oe", "o").Replace("ue", "u");
        var sb = new StringBuilder();
        foreach (var c in s.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return sb.ToString();
    }

    private static int Distanza(string a, string b)
    {
        var d = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (var j = 0; j <= b.Length; j++) d[0, j] = j;
        for (var i = 1; i <= a.Length; i++)
            for (var j = 1; j <= b.Length; j++)
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
        return d[a.Length, b.Length];
    }

    /// <summary>Somiglianza 0-100 tra due frasi (per shadowing e conversazione col riconoscimento vocale).</summary>
    public static int Somiglianza(string detto, string attesa)
    {
        var a = Normalizza(Pulisci(attesa));
        var b = Normalizza(Pulisci(detto));
        if (a.Length == 0 && b.Length == 0) return 100;
        var parolaA = Parole().Matches(a).Select(m => m.Value).ToList();
        var parolaB = Parole().Matches(b).Select(m => m.Value).ToHashSet();
        if (parolaA.Count == 0) return 0;
        return (int)Math.Round(100.0 * parolaA.Count(parolaB.Contains) / parolaA.Count);
    }
}
