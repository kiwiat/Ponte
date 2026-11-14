using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Ponte.Data;

namespace Ponte.Services;

public record VoceCoda(string CartaId, Direzione Direzione);

/// <summary>Una sessione di carte a metà: la coda che resta, nell'ordine, e i conteggi fatti finora.</summary>
public record StatoSessione(ModoSessione Modo, List<VoceCoda> Coda, int Fatte, int Nuove, int Secondi);

/// <summary>Shadowing a metà: le frasi scelte per oggi e quella a cui ero arrivato.</summary>
public record StatoShadowing(List<string> Frasi, int Indice);

/// <summary>Dialogo a metà: quale, a che battuta, quali frasi ho già aggiunto alle carte.</summary>
public record StatoConversazione(string DialogoId, int Passo, List<int> Aggiunte);

/// <summary>
/// Gli esercizi iniziati e non finiti. Se esco a metà, quando torno riprendo da lì;
/// un esercizio risulta fatto solo quando lo finisco. Valgono per il giorno in cui sono iniziati.
/// </summary>
public class EserciziInCorso(IDbContextFactory<PonteDb> fabbrica, TimeProvider orologio)
{
    public const string Sessione = "sessione";
    public const string Shadowing = "shadowing";
    public const string Conversazione = "conversazione";
    public const string SessioneIA = "ia";
    public const string Lettura = "lettura";
    public const string LetturaIA = "lettura-ia";

    private DateOnly Oggi => DateOnly.FromDateTime(orologio.GetLocalNow().DateTime);

    /// <summary>Lo stato salvato oggi, o null. Quelli dei giorni passati si scartano.</summary>
    public async Task<T?> LeggiAsync<T>(string tipo) where T : class
    {
        await using var db = await fabbrica.CreateDbContextAsync();
        var e = await db.EserciziInCorso.FindAsync(tipo);
        if (e is null) return null;
        if (e.Giorno != Oggi)
        {
            db.EserciziInCorso.Remove(e);
            await db.SaveChangesAsync();
            return null;
        }
        try
        {
            return JsonSerializer.Deserialize<T>(e.Stato);
        }
        catch (JsonException)
        {
            return null; // stato di una versione vecchia: si riparte
        }
    }

    public async Task SalvaAsync<T>(string tipo, T stato)
    {
        await using var db = await fabbrica.CreateDbContextAsync();
        var e = await db.EserciziInCorso.FindAsync(tipo);
        if (e is null)
        {
            e = new EsercizioInCorso { Tipo = tipo, Stato = "" };
            db.EserciziInCorso.Add(e);
        }
        e.Giorno = Oggi;
        e.Stato = JsonSerializer.Serialize(stato);
        e.Aggiornato = orologio.GetLocalNow().DateTime;
        await db.SaveChangesAsync();
    }

    public async Task ChiudiAsync(string tipo)
    {
        await using var db = await fabbrica.CreateDbContextAsync();
        await db.EserciziInCorso.Where(e => e.Tipo == tipo).ExecuteDeleteAsync();
    }

    /// <summary>Tipi degli esercizi in corso oggi.</summary>
    public async Task<HashSet<string>> TipiAsync()
    {
        await using var db = await fabbrica.CreateDbContextAsync();
        var oggi = Oggi;
        return (await db.EserciziInCorso.Where(e => e.Giorno == oggi).Select(e => e.Tipo).ToListAsync()).ToHashSet();
    }
}
