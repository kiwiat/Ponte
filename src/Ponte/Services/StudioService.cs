using Microsoft.EntityFrameworkCore;
using Ponte.Data;

namespace Ponte.Services;

public record PianoGiorno(string LinguaAttiva, int Ripassi, int Nuove, int Manutenzione, bool Completato, int Serie)
{
    public int Totale => Ripassi + Nuove + Manutenzione;

    /// <summary>Stima grossolana: ~10 s per un ripasso, ~30 s per una carta nuova.</summary>
    public int Minuti => (int)Math.Ceiling((Ripassi * 10 + Manutenzione * 10 + Nuove * 30) / 60.0);
}

public record StatoLingua(Lingua Lingua, int Totale, int MaiViste, int InApprendimento, int Consolidate, int DaRipassare);

public record GiornoGrafico(DateOnly Data, int Ripassi, bool Completato);

public record Statistiche(
    int Serie,
    int SerieMigliore,
    int RipassiTotali,
    IReadOnlyList<StatoLingua> Lingue,
    IReadOnlyList<GiornoGrafico> UltimiGiorni,
    IReadOnlyList<GiornoGrafico> Previsione);

public record NuovaCartaDati(string Lingua, string Testo, string Traduzione, TipoCarta Tipo, string? Ponte, string? Note);

/// <summary>
/// La sessione del giorno e tutto ciò che legge o scrive i progressi.
/// </summary>
public class StudioService(IDbContextFactory<PonteDb> fabbrica, TimeProvider orologio)
{
    /// <summary>Una carta si considera consolidata quando l'intervallo arriva a 3 settimane.</summary>
    public const int GiorniConsolidata = 21;

    public DateOnly Oggi => DateOnly.FromDateTime(orologio.GetLocalNow().DateTime);

    public async Task<Impostazioni> ImpostazioniAsync()
    {
        await using var db = await fabbrica.CreateDbContextAsync();
        return await LeggiImpostazioni(db);
    }

    public async Task SalvaImpostazioniAsync(Impostazioni nuove)
    {
        await using var db = await fabbrica.CreateDbContextAsync();
        var imp = await LeggiImpostazioni(db);
        imp.LinguaAttiva = Lingue.Da(nuove.LinguaAttiva).Codice;
        imp.NuovePerGiorno = Math.Clamp(nuove.NuovePerGiorno, 0, 100);
        imp.RipassiManutenzione = Math.Clamp(nuove.RipassiManutenzione, 0, 200);
        imp.LetturaAutomatica = nuove.LetturaAutomatica;
        imp.VelocitaVoce = Math.Clamp(nuove.VelocitaVoce, 0.5, 1.5);
        await db.SaveChangesAsync();
    }

    public async Task<PianoGiorno> PianoAsync()
    {
        await using var db = await fabbrica.CreateDbContextAsync();
        var imp = await LeggiImpostazioni(db);
        var (ripassi, nuove, manutenzione) = await Componi(db, imp);
        var completato = await db.Giorni.AnyAsync(g => g.Data == Oggi && g.Completato);
        return new PianoGiorno(imp.LinguaAttiva, ripassi.Count, nuove.Count, manutenzione.Count, completato, await SerieAsync(db));
    }

    /// <summary>
    /// Ripassi della lingua attiva con le carte nuove intercalate (una ogni tre ripassi),
    /// poi il ripasso leggero dell'altra lingua.
    /// </summary>
    public async Task<List<Carta>> CostruisciSessioneAsync()
    {
        await using var db = await fabbrica.CreateDbContextAsync();
        var imp = await LeggiImpostazioni(db);
        var (ripassi, nuove, manutenzione) = await Componi(db, imp);

        var sessione = new List<Carta>(ripassi.Count + nuove.Count + manutenzione.Count);
        var n = 0;

        for (var i = 0; i < ripassi.Count; i++)
        {
            sessione.Add(ripassi[i]);
            if ((i + 1) % 3 == 0 && n < nuove.Count) sessione.Add(nuove[n++]);
        }

        sessione.AddRange(nuove.Skip(n));
        sessione.AddRange(manutenzione);
        return sessione;
    }

    private async Task<(List<Carta> Ripassi, List<Carta> Nuove, List<Carta> Manutenzione)> Componi(PonteDb db, Impostazioni imp)
    {
        var oggi = Oggi;
        var attiva = imp.LinguaAttiva;
        var altra = Lingue.Altra(attiva);

        var ripassi = await db.Carte.Include(c => c.Stato)
            .Where(c => c.Lingua == attiva && c.Stato != null && c.Stato.Scadenza <= oggi)
            .OrderBy(c => c.Stato!.Scadenza).ThenBy(c => c.Ordine)
            .ToListAsync();

        var nuoveOggi = await db.Ripassi.CountAsync(r => r.Giorno == oggi && r.Nuova && r.Lingua == attiva);
        var nuove = await db.Carte
            .Where(c => c.Lingua == attiva && c.Stato == null)
            .OrderByDescending(c => c.DaUtente).ThenBy(c => c.Ordine).ThenBy(c => c.Mazzo)
            .Take(Math.Max(0, imp.NuovePerGiorno - nuoveOggi))
            .ToListAsync();

        var manutenzioneOggi = await db.Ripassi.Where(r => r.Giorno == oggi && r.Lingua == altra)
            .Select(r => r.CartaId).Distinct().CountAsync();
        var manutenzione = await db.Carte.Include(c => c.Stato)
            .Where(c => c.Lingua == altra && c.Stato != null && c.Stato.Scadenza <= oggi)
            .OrderBy(c => c.Stato!.Scadenza)
            .Take(Math.Max(0, imp.RipassiManutenzione - manutenzioneOggi))
            .ToListAsync();

        return (ripassi, nuove, manutenzione);
    }

    public async Task<StatoCarta> ValutaAsync(string cartaId, Voto voto)
    {
        await using var db = await fabbrica.CreateDbContextAsync();
        var carta = await db.Carte.Include(c => c.Stato).FirstAsync(c => c.Id == cartaId);
        var oggi = Oggi;
        var nuova = carta.Stato is null;
        var p = Srs.Pianifica(carta.Stato, voto);

        var stato = carta.Stato ??= new StatoCarta { CartaId = carta.Id, PrimaVolta = oggi };
        stato.Ripetizioni = p.Ripetizioni;
        stato.Intervallo = p.Intervallo;
        stato.Facilita = p.Facilita;
        stato.Errori = p.Errori;
        stato.Scadenza = oggi.AddDays(p.Intervallo);
        stato.UltimoRipasso = oggi;

        db.Ripassi.Add(new Ripasso
        {
            CartaId = carta.Id,
            Lingua = carta.Lingua,
            Giorno = oggi,
            Quando = orologio.GetLocalNow().DateTime,
            Voto = (int)voto,
            Nuova = nuova,
        });

        await db.SaveChangesAsync();
        return stato;
    }

    public async Task CompletaGiornoAsync()
    {
        await using var db = await fabbrica.CreateDbContextAsync();
        var giorno = await db.Giorni.FindAsync(Oggi);
        if (giorno is null) db.Giorni.Add(new GiornoStudio { Data = Oggi, Completato = true });
        else giorno.Completato = true;
        await db.SaveChangesAsync();
    }

    public async Task<int> SerieAsync()
    {
        await using var db = await fabbrica.CreateDbContextAsync();
        return await SerieAsync(db);
    }

    private async Task<int> SerieAsync(PonteDb db)
    {
        var giorni = (await db.Giorni.Where(g => g.Completato).Select(g => g.Data).ToListAsync()).ToHashSet();
        return Serie(giorni, Oggi);
    }

    /// <summary>Giorni consecutivi con la sessione finita. Oggi non interrompe la serie finché non è finito.</summary>
    public static int Serie(IReadOnlySet<DateOnly> completati, DateOnly oggi)
    {
        var giorno = completati.Contains(oggi) ? oggi : oggi.AddDays(-1);
        var n = 0;
        while (completati.Contains(giorno))
        {
            n++;
            giorno = giorno.AddDays(-1);
        }
        return n;
    }

    public static int SerieMigliore(IEnumerable<DateOnly> completati)
    {
        int migliore = 0, corrente = 0;
        DateOnly? precedente = null;
        foreach (var d in completati.Order())
        {
            corrente = precedente?.AddDays(1) == d ? corrente + 1 : 1;
            migliore = Math.Max(migliore, corrente);
            precedente = d;
        }
        return migliore;
    }

    public async Task<Statistiche> StatisticheAsync()
    {
        await using var db = await fabbrica.CreateDbContextAsync();
        var oggi = Oggi;

        var completati = await db.Giorni.Where(g => g.Completato).Select(g => g.Data).ToListAsync();
        var insieme = completati.ToHashSet();

        var perLingua = new List<StatoLingua>();
        foreach (var l in Lingue.Tutte)
        {
            var carte = db.Carte.Where(c => c.Lingua == l.Codice);
            perLingua.Add(new StatoLingua(
                l,
                await carte.CountAsync(),
                await carte.CountAsync(c => c.Stato == null),
                await carte.CountAsync(c => c.Stato != null && c.Stato.Intervallo < GiorniConsolidata),
                await carte.CountAsync(c => c.Stato != null && c.Stato.Intervallo >= GiorniConsolidata),
                await carte.CountAsync(c => c.Stato != null && c.Stato.Scadenza <= oggi)));
        }

        var dal = oggi.AddDays(-13);
        var ripassiPerGiorno = await db.Ripassi.Where(r => r.Giorno >= dal)
            .GroupBy(r => r.Giorno).Select(g => new { g.Key, N = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.N);
        var ultimi = Enumerable.Range(0, 14).Select(i => dal.AddDays(i))
            .Select(d => new GiornoGrafico(d, ripassiPerGiorno.GetValueOrDefault(d), insieme.Contains(d)))
            .ToList();

        var al = oggi.AddDays(6);
        var scadenze = await db.Stati.Where(s => s.Scadenza <= al)
            .GroupBy(s => s.Scadenza < oggi ? oggi : s.Scadenza)
            .Select(g => new { g.Key, N = g.Count() })
            .ToListAsync();
        var previsione = Enumerable.Range(0, 7).Select(i => oggi.AddDays(i))
            .Select(d => new GiornoGrafico(d, scadenze.Where(s => s.Key == d).Sum(s => s.N), false))
            .ToList();

        return new Statistiche(
            Serie(insieme, oggi),
            SerieMigliore(completati),
            await db.Ripassi.CountAsync(),
            perLingua,
            ultimi,
            previsione);
    }

    public async Task<List<Carta>> CercaCarteAsync(string? lingua, string? testo, bool soloMie, int limite = 200)
    {
        await using var db = await fabbrica.CreateDbContextAsync();
        var q = db.Carte.Include(c => c.Stato).AsQueryable();
        if (!string.IsNullOrEmpty(lingua)) q = q.Where(c => c.Lingua == lingua);
        if (soloMie) q = q.Where(c => c.DaUtente);
        if (!string.IsNullOrWhiteSpace(testo))
        {
            var t = $"%{testo.Trim()}%";
            q = q.Where(c => EF.Functions.Like(c.Testo, t) || EF.Functions.Like(c.Traduzione, t));
        }
        return await q.OrderByDescending(c => c.DaUtente).ThenBy(c => c.Lingua).ThenBy(c => c.Ordine).ThenBy(c => c.Mazzo)
            .Take(limite).ToListAsync();
    }

    public async Task<Carta> AggiungiCartaAsync(NuovaCartaDati dati)
    {
        await using var db = await fabbrica.CreateDbContextAsync();
        var carta = new Carta
        {
            Id = $"mia-{Guid.NewGuid():N}"[..16],
            Lingua = Lingue.Da(dati.Lingua).Codice,
            Testo = dati.Testo.Trim(),
            Traduzione = dati.Traduzione.Trim(),
            Tipo = dati.Tipo,
            Ponte = string.IsNullOrWhiteSpace(dati.Ponte) ? null : dati.Ponte.Trim(),
            Note = string.IsNullOrWhiteSpace(dati.Note) ? null : dati.Note.Trim(),
            DaUtente = true,
            Mazzo = "mie",
        };
        db.Carte.Add(carta);
        await db.SaveChangesAsync();
        return carta;
    }

    public async Task EliminaCartaAsync(string id)
    {
        await using var db = await fabbrica.CreateDbContextAsync();
        await db.Carte.Where(c => c.Id == id && c.DaUtente).ExecuteDeleteAsync();
    }

    private static async Task<Impostazioni> LeggiImpostazioni(PonteDb db)
    {
        var imp = await db.Impostazioni.FindAsync(1);
        if (imp is null)
        {
            imp = new Impostazioni();
            db.Impostazioni.Add(imp);
            await db.SaveChangesAsync();
        }
        return imp;
    }
}
