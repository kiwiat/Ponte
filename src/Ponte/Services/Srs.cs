using Ponte.Data;

namespace Ponte.Services;

public enum Voto { DiNuovo = 0, Difficile = 1, Bene = 2, Facile = 3 }

public record Pianificazione(int Ripetizioni, int Intervallo, double Facilita, int Errori, double Stabilita, double Difficolta);

/// <summary>
/// Sceglie l'algoritmo dalle impostazioni e calcola il prossimo ripasso.
/// </summary>
public static class Pianificatore
{
    public static Pianificazione Pianifica(StatoCarta? stato, Voto voto, DateOnly oggi, Impostazioni imp)
    {
        if (imp.Algoritmo == "sm2") return Sm2.Pianifica(stato, voto);

        var p = Fsrs.Pianifica(stato, voto, oggi, imp.RitenzioneDesiderata);
        return p with { Intervallo = Fsrs.Anteprima(stato, oggi, imp.RitenzioneDesiderata)[(int)voto] };
    }

    /// <summary>Fra quanti giorni tornerebbe la carta per ciascun voto (da mostrare sui pulsanti).</summary>
    public static int[] Anteprima(StatoCarta? stato, DateOnly oggi, Impostazioni imp) =>
        imp.Algoritmo == "sm2"
            ? Enum.GetValues<Voto>().Select(v => Sm2.Pianifica(stato, v).Intervallo).ToArray()
            : Fsrs.Anteprima(stato, oggi, imp.RitenzioneDesiderata);

    public static string Etichetta(Voto voto) => voto switch
    {
        Voto.DiNuovo => "Di nuovo",
        Voto.Difficile => "Difficile",
        Voto.Bene => "Bene",
        _ => "Facile",
    };

    public static string FormattaIntervallo(int giorni) => giorni switch
    {
        1 => "domani",
        < 30 => $"{giorni} giorni",
        < 365 => $"{giorni / 30.0:0.#} mesi",
        _ => $"{giorni / 365.0:0.#} anni",
    };
}

/// <summary>
/// SM-2, l'algoritmo classico di Anki: l'intervallo si moltiplica per un fattore di facilità.
/// </summary>
public static class Sm2
{
    public const double FacilitaMinima = 1.3;

    public static Pianificazione Pianifica(StatoCarta? stato, Voto voto)
    {
        var rip = stato?.Ripetizioni ?? 0;
        var intervallo = stato?.Intervallo ?? 0;
        var facilita = stato?.Facilita ?? 2.5;
        var errori = stato?.Errori ?? 0;

        if (voto == Voto.DiNuovo)
            return new Pianificazione(0, 1, Math.Max(FacilitaMinima, facilita - 0.2), errori + 1, stato?.Stabilita ?? 0, stato?.Difficolta ?? 0);

        if (voto == Voto.Difficile) facilita = Math.Max(FacilitaMinima, facilita - 0.15);
        if (voto == Voto.Facile) facilita += 0.15;

        intervallo = rip switch
        {
            0 => voto == Voto.Facile ? 4 : 1,
            1 => voto switch { Voto.Difficile => 3, Voto.Bene => 6, _ => 8 },
            _ => voto switch
            {
                Voto.Difficile => Math.Max(intervallo + 1, (int)Math.Round(intervallo * 1.2)),
                Voto.Bene => (int)Math.Round(intervallo * facilita),
                _ => (int)Math.Round(intervallo * facilita * 1.3),
            },
        };

        return new Pianificazione(rip + 1, Math.Max(1, intervallo), Math.Round(facilita, 2), errori, stato?.Stabilita ?? 0, stato?.Difficolta ?? 0);
    }
}

/// <summary>
/// FSRS 4.5 (Free Spaced Repetition Scheduler, quello di Anki moderno) con i parametri predefiniti.
/// Modella per ogni carta stabilità S (giorni per scendere al 90% di probabilità di ricordo)
/// e difficoltà D (1-10), e fissa il ripasso quando la probabilità scende alla ritenzione desiderata.
/// </summary>
public static class Fsrs
{
    public static readonly double[] W =
    [
        0.4872, 1.4003, 3.7145, 13.8206, 5.1618, 1.2298, 0.8975, 0.031,
        1.6474, 0.1367, 1.0461, 2.1072, 0.0793, 0.3246, 1.587, 0.2272, 2.8755,
    ];

    private const double Decay = -0.5;
    private static readonly double Factor = Math.Pow(0.9, 1 / Decay) - 1; // 19/81

    public const int IntervalloMassimo = 36500;

    /// <summary>Probabilità di ricordare dopo t giorni con stabilità s.</summary>
    public static double Ricordo(double giorni, double stabilita) =>
        Math.Pow(1 + Factor * giorni / stabilita, Decay);

    public static int Intervallo(double stabilita, double ritenzione) =>
        Math.Clamp((int)Math.Round(stabilita / Factor * (Math.Pow(ritenzione, 1 / Decay) - 1)), 1, IntervalloMassimo);

    public static Pianificazione Pianifica(StatoCarta? stato, Voto voto, DateOnly oggi, double ritenzione)
    {
        var g = (int)voto + 1; // 1 = di nuovo … 4 = facile
        var errori = (stato?.Errori ?? 0) + (voto == Voto.DiNuovo ? 1 : 0);
        var rip = voto == Voto.DiNuovo ? 0 : (stato?.Ripetizioni ?? 0) + 1;
        var facilita = stato?.Facilita ?? 2.5;

        double s, d;
        if (stato is null)
        {
            s = W[g - 1];
            d = DifficoltaIniziale(g);
        }
        else
        {
            var (s0, d0) = StatoAttuale(stato);
            var trascorsi = Math.Max(0, oggi.DayNumber - stato.UltimoRipasso.DayNumber);
            var r = Ricordo(trascorsi, s0);
            d = ProssimaDifficolta(d0, g);
            s = voto == Voto.DiNuovo ? StabilitaDopoErrore(d0, s0, r) : StabilitaDopoRicordo(d0, s0, r, g);
        }

        var intervallo = voto == Voto.DiNuovo ? 1 : Intervallo(s, ritenzione);
        return new Pianificazione(rip, intervallo, facilita, errori, Math.Round(s, 4), Math.Round(d, 4));
    }

    /// <summary>
    /// Intervalli per i quattro voti, in ordine crescente come in Anki (Difficile &lt; Bene &lt; Facile).
    /// </summary>
    public static int[] Anteprima(StatoCarta? stato, DateOnly oggi, double ritenzione)
    {
        var i = Enum.GetValues<Voto>().Select(v => Pianifica(stato, v, oggi, ritenzione).Intervallo).ToArray();
        i[2] = Math.Max(i[2], i[1] + (stato is null ? 0 : 1));
        i[3] = Math.Max(i[3], i[2] + 1);
        return i;
    }

    /// <summary>Stato FSRS; per le carte studiate con SM-2 lo stima da intervallo e facilità.</summary>
    public static (double S, double D) StatoAttuale(StatoCarta stato) =>
        stato.Stabilita > 0
            ? (stato.Stabilita, stato.Difficolta)
            : (Math.Max(stato.Intervallo, 1), Math.Clamp(5 + (2.5 - stato.Facilita) * 3.3, 1, 10));

    private static double DifficoltaIniziale(int g) => Math.Clamp(W[4] - (g - 3) * W[5], 1, 10);

    private static double ProssimaDifficolta(double d, int g)
    {
        var nuova = d - W[6] * (g - 3);
        return Math.Clamp(W[7] * DifficoltaIniziale(4) + (1 - W[7]) * nuova, 1, 10);
    }

    private static double StabilitaDopoRicordo(double d, double s, double r, int g)
    {
        var penalita = g == 2 ? W[15] : 1;
        var bonus = g == 4 ? W[16] : 1;
        return s * (Math.Exp(W[8]) * (11 - d) * Math.Pow(s, -W[9]) * (Math.Exp(W[10] * (1 - r)) - 1) * penalita * bonus + 1);
    }

    private static double StabilitaDopoErrore(double d, double s, double r) =>
        Math.Min(s, W[11] * Math.Pow(d, -W[12]) * (Math.Pow(s + 1, W[13]) - 1) * Math.Exp(W[14] * (1 - r)));
}
