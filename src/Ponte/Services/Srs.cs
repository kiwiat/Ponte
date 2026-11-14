using Ponte.Data;

namespace Ponte.Services;

public enum Voto { DiNuovo = 0, Difficile = 1, Bene = 2, Facile = 3 }

public record Pianificazione(int Ripetizioni, int Intervallo, double Facilita, int Errori);

/// <summary>
/// Ripetizione dilazionata: variante di SM-2 come in Anki.
/// Più una carta è facile, più si allunga l'intervallo prima di rivederla.
/// </summary>
public static class Srs
{
    public const double FacilitaMinima = 1.3;

    public static Pianificazione Pianifica(StatoCarta? stato, Voto voto)
    {
        var rip = stato?.Ripetizioni ?? 0;
        var intervallo = stato?.Intervallo ?? 0;
        var facilita = stato?.Facilita ?? 2.5;
        var errori = stato?.Errori ?? 0;

        if (voto == Voto.DiNuovo)
        {
            // Dimenticata: si ricomincia, la carta torna anche più tardi nella stessa sessione.
            return new Pianificazione(0, 1, Math.Max(FacilitaMinima, facilita - 0.2), errori + 1);
        }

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

        return new Pianificazione(rip + 1, Math.Max(1, intervallo), Math.Round(facilita, 2), errori);
    }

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
