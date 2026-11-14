using Microsoft.EntityFrameworkCore;
using Ponte.Data;

namespace Ponte.Services;

/// <summary>Che tipo di sessione fare.</summary>
public enum ModoSessione
{
    /// <summary>Sessione del giorno: ripassi + nuove + produzione + ripasso leggero dell'altra lingua.</summary>
    Giorno,

    /// <summary>Solo le carte in scadenza, niente di nuovo.</summary>
    Ripasso,

    /// <summary>Un blocco extra di carte nuove, oltre il limite del giorno.</summary>
    Nuove,

    /// <summary>Solo produzione e completamento: allenarsi a dire e scrivere.</summary>
    Attive,

    /// <summary>Solo carte di grammatica (articoli e genere): ripassi più un blocco di nuove.</summary>
    Grammatica,
}

public record ElementoSessione(Carta Carta, Direzione Direzione)
{
    public StatoCarta? Stato => Carta.StatoDi(Direzione);
}

public record PianoGiorno(
    string LinguaAttiva,
    int Ripassi,
    int Nuove,
    int NuoveAttive,
    int NuoveGrammatica,
    int Manutenzione,
    bool Completato,
    int Serie,
    int SecondiStudio,
    int SecondiShadowing,
    int SecondiConversazione)
{
    public int Totale => Ripassi + Nuove + NuoveAttive + NuoveGrammatica + Manutenzione;

    /// <summary>Stima: ~10 s per un ripasso, ~30 s per una carta nuova, ~20 s per una attiva o di grammatica.</summary>
    public int Minuti => (int)Math.Ceiling((Ripassi * 10 + Manutenzione * 10 + Nuove * 30 + (NuoveAttive + NuoveGrammatica) * 20) / 60.0);
}

public record Livello(string Codice, string Descrizione);

public record StatoLingua(
    Lingua Lingua,
    int Totale,
    int MaiViste,
    int InApprendimento,
    int Consolidate,
    int DaRipassare,
    int Attive,
    int AttiveConsolidate,
    int? Ritenzione,
    Livello Livello,
    int Grammatica,
    int GrammaticaIniziate,
    int GrammaticaConsolidate);

public record GiornoGrafico(DateOnly Data, int Ripassi, bool Completato, int Minuti = 0);

public record CartaDifficile(Carta Carta, int Errori);

public record Statistiche(
    int Serie,
    int SerieMigliore,
    int RipassiTotali,
    IReadOnlyList<StatoLingua> Lingue,
    IReadOnlyList<GiornoGrafico> UltimiGiorni,
    IReadOnlyList<GiornoGrafico> Previsione,
    IReadOnlyList<GiornoGrafico> Calendario,
    IReadOnlyList<GiornoStudio> Tempo,
    IReadOnlyList<CartaDifficile> Difficili);

public record NuovaCartaDati(string Lingua, string Testo, string Traduzione, TipoCarta Tipo, string? Ponte, string? Note);

/// <summary>
/// Le sessioni di studio e tutto ciò che legge o scrive i progressi.
/// </summary>
public class StudioService(IDbContextFactory<PonteDb> fabbrica, TimeProvider orologio)
{
    /// <summary>Una carta si considera consolidata quando l'intervallo arriva a 3 settimane.</summary>
    public const int GiorniConsolidata = 21;

    /// <summary>Il completamento di una frase deve arrivare a questo intervallo prima della produzione libera.</summary>
    public const int GiorniCompletamentoPerProduzione = 3;

    public DateOnly Oggi => DateOnly.FromDateTime(orologio.GetLocalNow().DateTime);

    // ---------- Impostazioni ----------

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
        imp.NuoveAttivePerGiorno = Math.Clamp(nuove.NuoveAttivePerGiorno, 0, 100);
        imp.NuoveGrammaticaPerGiorno = Math.Clamp(nuove.NuoveGrammaticaPerGiorno, 0, 100);
        imp.GiorniPerProduzione = Math.Clamp(nuove.GiorniPerProduzione, 1, 60);
        imp.RipassiManutenzione = Math.Clamp(nuove.RipassiManutenzione, 0, 200);
        imp.LetturaAutomatica = nuove.LetturaAutomatica;
        imp.VelocitaVoce = Math.Clamp(nuove.VelocitaVoce, 0.5, 1.5);
        imp.MinutiShadowing = Math.Clamp(nuove.MinutiShadowing, 1, 60);
        imp.RiconoscimentoVocale = nuove.RiconoscimentoVocale;
        imp.Algoritmo = nuove.Algoritmo == "sm2" ? "sm2" : "fsrs";
        imp.RitenzioneDesiderata = Math.Clamp(nuove.RitenzioneDesiderata, 0.8, 0.97);
        await db.SaveChangesAsync();
    }

    // ---------- Sessioni ----------

    public async Task<PianoGiorno> PianoAsync()
    {
        await using var db = await fabbrica.CreateDbContextAsync();
        var imp = await LeggiImpostazioni(db);
        var c = await Componi(db, imp, ModoSessione.Giorno);
        var giorno = await db.Giorni.FindAsync(Oggi);
        return new PianoGiorno(
            imp.LinguaAttiva, c.Ripassi.Count, c.Nuove.Count, c.NuoveAttive.Count, c.NuoveGrammatica.Count, c.Manutenzione.Count,
            giorno?.Completato ?? false, await SerieAsync(db),
            giorno?.SecondiStudio ?? 0, giorno?.SecondiShadowing ?? 0, giorno?.SecondiConversazione ?? 0);
    }

    /// <param name="tipiGrammatica">Nella modalità grammatica, solo questi tipi di carta (es. solo i verbi).</param>
    /// <param name="linguaGrammatica">Nella modalità grammatica, la lingua da allenare (di base quella attiva).</param>
    public async Task<List<ElementoSessione>> CostruisciSessioneAsync(
        ModoSessione modo = ModoSessione.Giorno, TipoCarta[]? tipiGrammatica = null, string? linguaGrammatica = null)
    {
        await using var db = await fabbrica.CreateDbContextAsync();
        var imp = await LeggiImpostazioni(db);
        var c = await Componi(db, imp, modo, tipiGrammatica, linguaGrammatica);

        // Le carte nuove in mezzo ai ripassi (una ogni tre), poi produzione, poi l'altra lingua.
        var sessione = new List<ElementoSessione>();
        var n = 0;
        for (var i = 0; i < c.Ripassi.Count; i++)
        {
            sessione.Add(c.Ripassi[i]);
            if ((i + 1) % 3 == 0 && n < c.Nuove.Count) sessione.Add(c.Nuove[n++]);
        }
        sessione.AddRange(c.Nuove.Skip(n));
        sessione.AddRange(c.NuoveGrammatica);
        sessione.AddRange(c.NuoveAttive);
        sessione.AddRange(c.Manutenzione);
        return sessione;
    }

    private record Composizione(
        List<ElementoSessione> Ripassi,
        List<ElementoSessione> Nuove,
        List<ElementoSessione> NuoveAttive,
        List<ElementoSessione> NuoveGrammatica,
        List<ElementoSessione> Manutenzione);

    private async Task<Composizione> Componi(PonteDb db, Impostazioni imp, ModoSessione modo, TipoCarta[]? tipiGrammatica = null, string? linguaGrammatica = null)
    {
        var oggi = Oggi;
        // La grammatica si può allenare in qualunque lingua, anche quella in manutenzione.
        var attiva = modo == ModoSessione.Grammatica && linguaGrammatica is { } scelta ? Lingue.Da(scelta).Codice : imp.LinguaAttiva;
        var altra = Lingue.Altra(attiva);

        var carte = await db.Carte.Include(c => c.Stati).AsNoTracking().ToListAsync();
        var diOggi = await db.Ripassi.Where(r => r.Giorno == oggi).ToListAsync();

        List<ElementoSessione> InScadenza(string lingua) => carte
            .Where(c => c.Lingua == lingua)
            .SelectMany(c => c.Stati.Where(s => s.Scadenza <= oggi).Select(s => new ElementoSessione(c, s.Direzione)))
            .OrderBy(e => e.Stato!.Scadenza).ThenBy(e => e.Carta.Ordine).ThenBy(e => e.Direzione)
            .ToList();

        var ripassi = InScadenza(attiva);
        if (modo == ModoSessione.Attive) ripassi = ripassi.Where(e => e.Direzione is Direzione.Produzione or Direzione.Completamento or Direzione.Ascolto).ToList();
        if (modo == ModoSessione.Grammatica)
            ripassi = ripassi.Where(e => e.Direzione == Direzione.Grammatica && (tipiGrammatica is null || tipiGrammatica.Contains(e.Carta.Tipo))).ToList();
        if (modo == ModoSessione.Nuove) ripassi = [];

        var nuove = new List<ElementoSessione>();
        if (modo is ModoSessione.Giorno or ModoSessione.Nuove)
        {
            var giaFatte = diOggi.Count(r => r.Nuova && r.Lingua == attiva && r.Direzione == Direzione.Riconoscimento);
            var quante = modo == ModoSessione.Nuove ? imp.NuovePerGiorno : Math.Max(0, imp.NuovePerGiorno - giaFatte);
            nuove = carte
                .Where(c => c.Lingua == attiva && !c.DiGrammatica && c.StatoDi(Direzione.Riconoscimento) is null)
                .OrderByDescending(c => c.DaUtente).ThenBy(c => c.Ordine).ThenBy(c => c.Mazzo)
                .Take(quante)
                .Select(c => new ElementoSessione(c, Direzione.Riconoscimento))
                .ToList();
        }

        var nuoveAttive = new List<ElementoSessione>();
        if (modo is ModoSessione.Giorno or ModoSessione.Attive)
        {
            var giaFatte = diOggi.Count(r => r.Nuova && r.Lingua == attiva && r.Direzione is Direzione.Produzione or Direzione.Completamento or Direzione.Ascolto);
            var quante = modo == ModoSessione.Attive ? imp.NuoveAttivePerGiorno : Math.Max(0, imp.NuoveAttivePerGiorno - giaFatte);
            nuoveAttive = carte
                .Where(c => c.Lingua == attiva)
                .Select(c => ProssimaDirezioneAttiva(c, imp.GiorniPerProduzione) is { } d ? new ElementoSessione(c, d) : null)
                .OfType<ElementoSessione>()
                .OrderBy(e => e.Carta.Ordine).ThenBy(e => e.Carta.Mazzo)
                .Take(quante)
                .ToList();
        }

        var nuoveGrammatica = new List<ElementoSessione>();
        if (modo is ModoSessione.Giorno or ModoSessione.Grammatica)
        {
            var giaFatte = diOggi.Count(r => r.Nuova && r.Lingua == attiva && r.Direzione == Direzione.Grammatica);
            var quante = modo == ModoSessione.Grammatica
                ? Math.Max(10, imp.NuoveGrammaticaPerGiorno)
                : Math.Max(0, imp.NuoveGrammaticaPerGiorno - giaFatte);
            nuoveGrammatica = carte
                .Where(c => c.Lingua == attiva && c.DiGrammatica && c.StatoDi(Direzione.Grammatica) is null
                            && (tipiGrammatica is null || tipiGrammatica.Contains(c.Tipo)))
                .OrderBy(c => c.Ordine).ThenBy(c => c.Mazzo)
                .Take(quante)
                .Select(c => new ElementoSessione(c, Direzione.Grammatica))
                .ToList();
        }

        var manutenzione = new List<ElementoSessione>();
        if (modo is ModoSessione.Giorno or ModoSessione.Ripasso)
        {
            var giaFatte = diOggi.Where(r => r.Lingua == altra).Select(r => r.CartaId).Distinct().Count();
            manutenzione = InScadenza(altra).Take(Math.Max(0, imp.RipassiManutenzione - giaFatte)).ToList();
        }

        return new Composizione(ripassi, nuove, nuoveAttive, nuoveGrammatica, manutenzione);
    }

    /// <summary>
    /// Quale direzione "attiva" sbloccare per una carta già riconosciuta bene, se c'è:
    /// le frasi passano prima dal completamento (scrivere la parola mancante), poi dalla produzione libera.
    /// </summary>
    public static Direzione? ProssimaDirezioneAttiva(Carta carta, int giorniPerProduzione)
    {
        if (carta.DiGrammatica) return null;
        var riconoscimento = carta.StatoDi(Direzione.Riconoscimento);
        if (riconoscimento is null || riconoscimento.Intervallo < giorniPerProduzione) return null;

        if (carta.Tipo == TipoCarta.Frase)
        {
            // Frasi: prima completare (scrivere la parola mancante), poi capirle solo ascoltando,
            // e quando il completamento è solido dirle partendo dall'italiano.
            var completamento = carta.StatoDi(Direzione.Completamento);
            if (completamento is null) return Direzione.Completamento;
            if (carta.StatoDi(Direzione.Ascolto) is null) return Direzione.Ascolto;
            if (completamento.Intervallo < GiorniCompletamentoPerProduzione) return null;
        }

        return carta.StatoDi(Direzione.Produzione) is null ? Direzione.Produzione : null;
    }

    public async Task<StatoCarta> ValutaAsync(string cartaId, Direzione direzione, Voto voto)
    {
        await using var db = await fabbrica.CreateDbContextAsync();
        var imp = await LeggiImpostazioni(db);
        var carta = await db.Carte.Include(c => c.Stati).FirstAsync(c => c.Id == cartaId);
        var oggi = Oggi;
        var stato = carta.StatoDi(direzione);
        var nuova = stato is null;
        var p = Pianificatore.Pianifica(stato, voto, oggi, imp);

        if (stato is null)
        {
            stato = new StatoCarta { CartaId = carta.Id, Direzione = direzione, PrimaVolta = oggi };
            carta.Stati.Add(stato);
        }

        stato.Ripetizioni = p.Ripetizioni;
        stato.Intervallo = p.Intervallo;
        stato.Facilita = p.Facilita;
        stato.Errori = p.Errori;
        stato.Stabilita = p.Stabilita;
        stato.Difficolta = p.Difficolta;
        stato.Scadenza = oggi.AddDays(p.Intervallo);
        stato.UltimoRipasso = oggi;

        db.Ripassi.Add(new Ripasso
        {
            CartaId = carta.Id,
            Lingua = carta.Lingua,
            Direzione = direzione,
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
        (await Giorno(db)).Completato = true;
        await db.SaveChangesAsync();
    }

    public enum Attivita { Studio, Shadowing, Conversazione }

    /// <summary>Somma il tempo passato su un'attività oggi.</summary>
    public async Task AggiungiTempoAsync(Attivita attivita, int secondi)
    {
        if (secondi <= 0) return;
        await using var db = await fabbrica.CreateDbContextAsync();
        var g = await Giorno(db);
        switch (attivita)
        {
            case Attivita.Studio: g.SecondiStudio += secondi; break;
            case Attivita.Shadowing: g.SecondiShadowing += secondi; break;
            default: g.SecondiConversazione += secondi; break;
        }
        await db.SaveChangesAsync();
    }

    private async Task<GiornoStudio> Giorno(PonteDb db)
    {
        var giorno = await db.Giorni.FindAsync(Oggi);
        if (giorno is null)
        {
            giorno = new GiornoStudio { Data = Oggi };
            db.Giorni.Add(giorno);
        }
        return giorno;
    }

    // ---------- Serie ----------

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

    // ---------- Livello e statistiche ----------

    /// <summary>
    /// Stima molto indicativa dal numero di carte riconosciute con sicurezza (intervallo di almeno una settimana).
    /// </summary>
    public static Livello StimaLivello(int conosciute) => conosciute switch
    {
        < 150 => new("A1", "principiante: frasi di sopravvivenza"),
        < 400 => new("A2", "elementare: situazioni quotidiane"),
        < 800 => new("A2", "elementare avanzato: conversazioni semplici"),
        _ => new("B1", "intermedio: puoi seguire contenuti per stranieri"),
    };

    public async Task<Livello> LivelloAsync(string lingua)
    {
        await using var db = await fabbrica.CreateDbContextAsync();
        var conosciute = await db.Stati.CountAsync(s =>
            s.Direzione == Direzione.Riconoscimento && s.Intervallo >= 7 && db.Carte.Any(c => c.Id == s.CartaId && c.Lingua == lingua));
        return StimaLivello(conosciute);
    }

    public async Task<Statistiche> StatisticheAsync()
    {
        await using var db = await fabbrica.CreateDbContextAsync();
        var oggi = Oggi;

        var completati = await db.Giorni.Where(g => g.Completato).Select(g => g.Data).ToListAsync();
        var insieme = completati.ToHashSet();
        var carte = await db.Carte.Include(c => c.Stati).AsNoTracking().ToListAsync();
        var dal30 = oggi.AddDays(-29);
        var ripassi30 = await db.Ripassi.Where(r => r.Giorno >= dal30 && !r.Nuova)
            .Select(r => new { r.Lingua, r.Voto }).ToListAsync();

        var perLingua = Lingue.Tutte.Select(l =>
        {
            var tutte = carte.Where(c => c.Lingua == l.Codice).ToList();
            var mie = tutte.Where(c => !c.DiGrammatica).ToList();
            var grammatica = tutte.Where(c => c.DiGrammatica).ToList();
            var gram = grammatica.Select(c => c.StatoDi(Direzione.Grammatica)).OfType<StatoCarta>().ToList();
            var ric = mie.Select(c => c.StatoDi(Direzione.Riconoscimento)).OfType<StatoCarta>().ToList();
            var attive = mie.SelectMany(c => c.Stati).Where(s => s.Direzione != Direzione.Riconoscimento).ToList();
            var risposte = ripassi30.Where(r => r.Lingua == l.Codice).ToList();
            return new StatoLingua(
                l,
                mie.Count,
                mie.Count - ric.Count,
                ric.Count(s => s.Intervallo < GiorniConsolidata),
                ric.Count(s => s.Intervallo >= GiorniConsolidata),
                tutte.SelectMany(c => c.Stati).Count(s => s.Scadenza <= oggi),
                attive.Count,
                attive.Count(s => s.Intervallo >= GiorniConsolidata),
                risposte.Count == 0 ? null : (int)Math.Round(100.0 * risposte.Count(r => r.Voto > 0) / risposte.Count),
                StimaLivello(ric.Count(s => s.Intervallo >= 7)),
                grammatica.Count,
                gram.Count,
                gram.Count(s => s.Intervallo >= GiorniConsolidata));
        }).ToList();

        var dal = oggi.AddDays(-7 * 18 + 1);
        var ripassiPerGiorno = await db.Ripassi.Where(r => r.Giorno >= dal)
            .GroupBy(r => r.Giorno).Select(g => new { g.Key, N = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.N);
        var giorni = await db.Giorni.Where(g => g.Data >= dal).ToDictionaryAsync(g => g.Data);

        GiornoGrafico Punto(DateOnly d) => new(
            d,
            ripassiPerGiorno.GetValueOrDefault(d),
            insieme.Contains(d),
            giorni.TryGetValue(d, out var g) ? (g.SecondiStudio + g.SecondiShadowing + g.SecondiConversazione + 59) / 60 : 0);

        var calendario = Enumerable.Range(0, oggi.DayNumber - dal.DayNumber + 1).Select(i => Punto(dal.AddDays(i))).ToList();

        var tempo = Enumerable.Range(0, 7).Select(i => oggi.AddDays(i - 6))
            .Select(d => giorni.GetValueOrDefault(d) ?? new GiornoStudio { Data = d })
            .ToList();

        var previsione = Enumerable.Range(0, 7).Select(i => oggi.AddDays(i))
            .Select(d => new GiornoGrafico(d, carte.SelectMany(c => c.Stati).Count(s => i0(s.Scadenza) == d), false))
            .ToList();
        DateOnly i0(DateOnly scadenza) => scadenza < oggi ? oggi : scadenza;

        var difficili = carte
            .Select(c => new CartaDifficile(c, c.Stati.Sum(s => s.Errori)))
            .Where(x => x.Errori > 0)
            .OrderByDescending(x => x.Errori).ThenBy(x => x.Carta.Ordine)
            .Take(10)
            .ToList();

        return new Statistiche(
            Serie(insieme, oggi),
            SerieMigliore(completati),
            await db.Ripassi.CountAsync(),
            perLingua,
            calendario.TakeLast(14).ToList(),
            previsione,
            calendario,
            tempo,
            difficili);
    }

    // ---------- Carte ----------

    public async Task<List<Carta>> CercaCarteAsync(string? lingua, string? testo, bool soloMie, int limite = 200)
    {
        await using var db = await fabbrica.CreateDbContextAsync();
        var q = db.Carte.Include(c => c.Stati).AsQueryable();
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

    public async Task<bool> EsisteTestoAsync(string lingua, string testo)
    {
        await using var db = await fabbrica.CreateDbContextAsync();
        return await db.Carte.AnyAsync(c => c.Lingua == lingua && c.Testo == testo.Trim());
    }

    public async Task EliminaCartaAsync(string id)
    {
        await using var db = await fabbrica.CreateDbContextAsync();
        await db.Carte.Where(c => c.Id == id && c.DaUtente).ExecuteDeleteAsync();
    }

    /// <summary>Carte con i loro stati, nell'ordine degli id richiesti (quelle sparite si saltano).</summary>
    public async Task<List<Carta>> CarteAsync(IEnumerable<string> ids)
    {
        var elenco = ids.ToList();
        await using var db = await fabbrica.CreateDbContextAsync();
        var trovate = await db.Carte.Include(c => c.Stati).AsNoTracking()
            .Where(c => elenco.Contains(c.Id)).ToDictionaryAsync(c => c.Id);
        return elenco.Where(trovate.ContainsKey).Select(id => trovate[id]).ToList();
    }

    /// <summary>Frasi per lo shadowing: prima quelle che sto imparando, poi le altre, mescolate ogni giorno.</summary>
    public async Task<List<Carta>> FrasiShadowingAsync(string lingua, int quante = 40)
    {
        await using var db = await fabbrica.CreateDbContextAsync();
        var frasi = await db.Carte.Include(c => c.Stati).AsNoTracking()
            .Where(c => c.Lingua == lingua && c.Tipo == TipoCarta.Frase)
            .ToListAsync();
        var caso = new Random(Oggi.DayNumber);
        return frasi
            .OrderBy(c => c.StatoDi(Direzione.Riconoscimento) is null ? 1 : 0)
            .ThenBy(c => c.StatoDi(Direzione.Riconoscimento) is null ? c.Ordine : caso.Next())
            .Take(quante)
            .ToList();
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
