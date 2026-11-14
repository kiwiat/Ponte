using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Ponte.Data;

namespace Ponte.Services;

public enum TipoSessioneIA { Libera, Giornata, GiocoDiRuolo, Discussione }

/// <summary>Come voglio fare la conversazione.</summary>
public record OpzioniSessioneIA(string Lingua, TipoSessioneIA Tipo, string? Tema, int Minuti, bool AVoce);

/// <summary>Una sessione con l'IA preparata (prompt copiato) ma senza ancora il resoconto: resta in corso.</summary>
public record StatoSessioneIA(OpzioniSessioneIA Opzioni, string Prompt);

/// <summary>Quello che Ponte sa dei miei progressi, da raccontare all'IA.</summary>
public record ProfiloStudio(
    Lingua Lingua,
    Livello Livello,
    int ParoleSicure,
    int CarteViste,
    int? Ritenzione,
    int? PrecisioneArticoli,
    int? PrecisioneVerbi,
    IReadOnlyList<Carta> InStudio,
    IReadOnlyList<CartaDifficile> Difficili,
    IReadOnlyList<ErroreIA> ErroriUltimaSessione,
    int SessioniFatte);

public record ErroreIA(string Detto, string Corretto, string? Traduzione, string? Regola);

public record VoceIA(string Testo, string Traduzione);

public record ResocontoIA(
    bool Trovato,
    string? Lingua,
    IReadOnlyList<ErroreIA> Errori,
    IReadOnlyList<VoceIA> Frasi,
    IReadOnlyList<VoceIA> Parole,
    IReadOnlyList<string> DaMigliorare)
{
    public bool Vuoto => Errori.Count + Frasi.Count + Parole.Count + DaMigliorare.Count == 0;
}

/// <summary>
/// Conversazioni con un'IA esterna senza API: Ponte prepara un prompt su misura da incollare
/// (Claude, o qualsiasi altra IA), e poi legge il resoconto che l'IA scrive alla fine.
/// </summary>
public class SessioniIA(IDbContextFactory<PonteDb> fabbrica, StudioService studio, TimeProvider orologio)
{
    public static readonly string[] GiochiDiRuolo =
    [
        "Al ristorante: ordinare, chiedere consigli, pagare",
        "Dal medico: spiegare cosa non va",
        "Colloquio di lavoro: presentarsi e parlare della propria esperienza",
        "In albergo: c'è un problema con la camera",
        "Al telefono: prendere un appuntamento",
        "Primo giorno di lavoro: conoscere un collega nuovo",
        "Chiedere indicazioni a un passante",
    ];

    public async Task<ProfiloStudio> ProfiloAsync(string codiceLingua)
    {
        var lingua = Lingue.Da(codiceLingua);
        await using var db = await fabbrica.CreateDbContextAsync();

        var carte = await db.Carte.Include(c => c.Stati).AsNoTracking().Where(c => c.Lingua == lingua.Codice).ToListAsync();
        var vocabolario = carte.Where(c => !c.DiGrammatica).ToList();
        var riconoscimenti = vocabolario.Select(c => c.StatoDi(Direzione.Riconoscimento)).OfType<StatoCarta>().ToList();
        var sicure = riconoscimenti.Count(s => s.Intervallo >= 7);

        var dal = DateOnly.FromDateTime(orologio.GetLocalNow().DateTime).AddDays(-29);
        var risposte = await db.Ripassi.Where(r => r.Giorno >= dal && r.Lingua == lingua.Codice).ToListAsync();
        var tipi = carte.ToDictionary(c => c.Id, c => c.Tipo);
        int? Precisione(Func<Ripasso, bool> filtro)
        {
            var scelte = risposte.Where(filtro).ToList();
            return scelte.Count < 5 ? null : (int)Math.Round(100.0 * scelte.Count(r => r.Voto > 0) / scelte.Count);
        }
        TipoCarta? Tipo(Ripasso r) => tipi.TryGetValue(r.CartaId, out var t) ? t : null;

        // Le carte che sto imparando adesso: le più recenti, non ancora consolidate.
        var inStudio = vocabolario
            .Where(c => c.StatoDi(Direzione.Riconoscimento) is { Intervallo: < StudioService.GiorniConsolidata })
            .OrderByDescending(c => c.StatoDi(Direzione.Riconoscimento)!.UltimoRipasso).ThenBy(c => c.Ordine)
            .Take(40)
            .ToList();

        var difficili = vocabolario
            .Select(c => new CartaDifficile(c, c.Stati.Sum(s => s.Errori)))
            .Where(d => d.Errori > 0)
            .OrderByDescending(d => d.Errori)
            .Take(10)
            .ToList();

        var ultima = await db.SessioniIA.Where(s => s.Lingua == lingua.Codice).OrderByDescending(s => s.Data).FirstOrDefaultAsync();

        return new ProfiloStudio(
            lingua,
            StudioService.StimaLivello(sicure),
            sicure,
            riconoscimenti.Count,
            Precisione(r => r.Direzione != Direzione.Grammatica && !r.Nuova),
            Precisione(r => Tipo(r) is TipoCarta.Articolo or TipoCarta.Genere),
            Precisione(r => Tipo(r) is TipoCarta.Verbo),
            inStudio,
            difficili,
            ultima is null ? [] : LeggiResoconto(ultima.Resoconto).Errori.Take(5).ToList(),
            await db.SessioniIA.CountAsync(s => s.Lingua == lingua.Codice));
    }

    // ---------- Prompt ----------

    public static string Prompt(ProfiloStudio p, OpzioniSessioneIA o)
    {
        var nome = p.Lingua.Nome.ToLowerInvariant();
        var sb = new StringBuilder();

        sb.AppendLine($"Sei il mio partner di conversazione per allenare il {nome}. Io sono italiano, parlo anche inglese, e sto riattivando il {nome} con la mia app di studio, Ponte.");
        sb.AppendLine();
        sb.AppendLine("IL MIO LIVELLO");
        sb.AppendLine($"- Livello stimato: {p.Livello.Codice} ({p.Livello.Descrizione}).");
        sb.AppendLine($"- Riconosco con sicurezza circa {p.ParoleSicure} parole e frasi; ne ho viste {p.CarteViste}.");
        if (p.Ritenzione is { } r) sb.AppendLine($"- Nei ripassi degli ultimi 30 giorni ricordo il {r}% delle carte.");
        if (p.PrecisioneArticoli is { } a) sb.AppendLine($"- Esercizi sugli articoli (der/die/das, casi): {a}% di risposte giuste.");
        if (p.PrecisioneVerbi is { } v) sb.AppendLine($"- Esercizi sui verbi: {v}% di risposte giuste.");

        if (p.InStudio.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("PAROLE E FRASI CHE STO IMPARANDO (usale nella conversazione quando viene naturale, così le ripasso in contesto)");
            foreach (var c in p.InStudio) sb.AppendLine($"- {c.Testo} ({c.Traduzione})");
        }

        if (p.Difficili.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("LE MIE CARTE PIÙ DIFFICILI (fammele usare se capita)");
            foreach (var d in p.Difficili) sb.AppendLine($"- {d.Carta.Testo} ({d.Carta.Traduzione})");
        }

        if (p.ErroriUltimaSessione.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("ERRORI DELLA SESSIONE PRECEDENTE (fai attenzione se li ripeto)");
            foreach (var e in p.ErroriUltimaSessione) sb.AppendLine($"- {e.Detto} → {e.Corretto}");
        }

        sb.AppendLine();
        sb.AppendLine("LA SESSIONE");
        sb.AppendLine($"- {Descrizione(o, nome)}");
        sb.AppendLine($"- Durata: circa {o.Minuti} minuti.");
        sb.AppendLine(o.AVoce
            ? "- Parliamo a voce (modalità vocale): risposte brevi e naturali, niente elenchi, emoji o simboli finché conversiamo."
            : "- Scriviamo: niente elenchi né formattazione finché conversiamo, solo frasi normali.");

        sb.AppendLine();
        sb.AppendLine("REGOLE");
        sb.AppendLine($"1. Parla solo in {nome}, a un livello adatto al mio ({p.Livello.Codice}): frasi brevi, parole frequenti, niente giri complicati. Se salgo di livello, sali anche tu un po'.");
        sb.AppendLine("2. Rispondi con 1-3 frasi e chiudi quasi sempre con una domanda: devo parlare io più di te.");
        sb.AppendLine("3. Se sbaglio, non interrompere con spiegazioni: ripeti la mia frase in forma corretta, in modo naturale come farebbe un madrelingua gentile, e vai avanti.");
        sb.AppendLine($"4. Se scrivo o dico \"aiuto\", dammi in italiano un suggerimento su come dire quello che voglio, poi torniamo al {nome}.");
        sb.AppendLine("5. Se non capisco, riformula in modo più semplice.");
        sb.AppendLine($"6. Quando scrivo o dico \"FINE\" (o dopo circa {o.Minuti} minuti: chiedimi se vogliamo chiudere), scrivi SOLO il resoconto qui sotto, come testo semplice{(o.AVoce ? " anche se stavamo parlando a voce" : "")}, esattamente in questo formato: servirà a importarlo nella mia app.");
        sb.AppendLine();
        sb.AppendLine("=== PONTE REPORT ===");
        sb.AppendLine($"LINGUA: {p.Lingua.Codice}");
        sb.AppendLine("ERRORI:");
        sb.AppendLine("- detto: <la mia frase come l'ho detta> | corretto: <la frase corretta> | traduzione: <in italiano> | regola: <la regola in italiano, in una riga>");
        sb.AppendLine("FRASI:");
        sb.AppendLine($"- <frase utile in {nome} che mi è mancata o che ho usato male> | <traduzione italiana>");
        sb.AppendLine("PAROLE:");
        sb.AppendLine($"- <parola in {nome}{(p.Lingua.Codice == "de" ? ", con l'articolo se è un nome" : "")}> | <traduzione italiana>");
        sb.AppendLine("DA MIGLIORARE:");
        sb.AppendLine("- <un consiglio breve in italiano>");
        sb.AppendLine("=== FINE REPORT ===");
        sb.AppendLine();
        sb.AppendLine("Nel resoconto metti al massimo 8 errori (i più importanti), 8 frasi, 8 parole e 3 consigli. Una voce per riga. Non inventare errori che non ho fatto; se non ce ne sono, lascia la sezione vuota.");
        sb.AppendLine();
        sb.Append($"Cominciamo: salutami in {nome} e fammi la prima domanda.");
        return sb.ToString();
    }

    public static string Descrizione(OpzioniSessioneIA o, string nomeLingua) => o.Tipo switch
    {
        TipoSessioneIA.Giornata => "Tipo: raccontami la giornata. Fammi domande su cosa ho fatto oggi, come sto, cosa farò domani.",
        TipoSessioneIA.GiocoDiRuolo => $"Tipo: gioco di ruolo. Scena: {o.Tema}. Tu interpreti l'altra persona: resta nel personaggio e fai andare avanti la scena.",
        TipoSessioneIA.Discussione => $"Tipo: discussione. Tema: {o.Tema}. Chiedimi la mia opinione, fammi qualche obiezione semplice e aiutami ad argomentare in {nomeLingua}.",
        _ => "Tipo: chiacchierata libera. Scegli tu un argomento quotidiano adatto al mio livello e cambialo se la conversazione si spegne.",
    };

    public static string Etichetta(TipoSessioneIA t) => t switch
    {
        TipoSessioneIA.Giornata => "La mia giornata",
        TipoSessioneIA.GiocoDiRuolo => "Gioco di ruolo",
        TipoSessioneIA.Discussione => "Discussione",
        _ => "Chiacchierata libera",
    };

    // ---------- Resoconto ----------

    /// <summary>Grassetti e codice del markdown (non l'asterisco singolo, che può essere un punto elenco).</summary>
    private static readonly Regex Grassetto = new(@"\*\*|__|`");

    /// <summary>
    /// Legge il resoconto incollato. È tollerante: righe con "-", "•" o "*", grassetti, spazi,
    /// sezioni in qualsiasi ordine, testo prima e dopo i delimitatori.
    /// </summary>
    public static ResocontoIA LeggiResoconto(string testo)
    {
        var errori = new List<ErroreIA>();
        var frasi = new List<VoceIA>();
        var parole = new List<VoceIA>();
        var consigli = new List<string>();
        string? lingua = null, sezione = null;
        var trovato = false;

        foreach (var grezza in testo.Replace("\r", "").Split('\n'))
        {
            var riga = Grassetto.Replace(grezza, "").Trim();
            if (riga.Length == 0) continue;

            var maiuscola = riga.ToUpperInvariant();
            if (maiuscola.Contains("PONTE REPORT")) { trovato = true; continue; }
            if (maiuscola.Contains("FINE REPORT")) { sezione = null; continue; }
            if (maiuscola.StartsWith("LINGUA:")) { lingua = riga[7..].Trim().ToLowerInvariant(); trovato = true; continue; }

            var titolo = maiuscola.TrimEnd(':').Trim();
            if (titolo is "ERRORI" or "FRASI" or "PAROLE" or "DA MIGLIORARE") { sezione = titolo; trovato = true; continue; }

            // Una voce ha un punto elenco; nelle sezioni con "|" basta il separatore.
            var elenco = riga.StartsWith('-') || riga.StartsWith('•') || riga.StartsWith('*') || char.IsDigit(riga[0]);
            if (sezione is null || !(elenco || (sezione != "DA MIGLIORARE" && riga.Contains('|')))) continue;
            var voce = Regex.Replace(riga, @"^([-•*]|\d+[.)])\s*", "").Trim();
            if (voce.Length == 0 || voce.StartsWith('<')) continue;

            switch (sezione)
            {
                case "ERRORI" when LeggiErrore(voce) is { } e: errori.Add(e); break;
                case "FRASI" when LeggiVoce(voce) is { } f: frasi.Add(f); break;
                case "PAROLE" when LeggiVoce(voce) is { } w: parole.Add(w); break;
                case "DA MIGLIORARE": consigli.Add(voce); break;
            }
        }

        return new ResocontoIA(trovato, lingua, errori, frasi, parole, consigli);
    }

    private static ErroreIA? LeggiErrore(string voce)
    {
        var campi = new Dictionary<string, string>();
        var senzaChiave = new List<string>();
        foreach (var parte in voce.Split('|').Select(p => p.Trim()).Where(p => p.Length > 0))
        {
            var m = Regex.Match(parte, @"^(detto|corretto|traduzione|regola)\s*:\s*(.*)$", RegexOptions.IgnoreCase);
            if (m.Success) campi[m.Groups[1].Value.ToLowerInvariant()] = m.Groups[2].Value.Trim();
            else senzaChiave.Add(parte);
        }
        // Se l'IA ha dimenticato le etichette, vale l'ordine: detto | corretto | traduzione | regola.
        string? Campo(string chiave, int posizione) =>
            campi.TryGetValue(chiave, out var v) ? v : senzaChiave.ElementAtOrDefault(posizione);

        var detto = Campo("detto", 0);
        var corretto = Campo("corretto", 1);
        if (string.IsNullOrWhiteSpace(detto) || string.IsNullOrWhiteSpace(corretto)) return null;
        return new ErroreIA(detto, corretto, Vuoto(Campo("traduzione", 2)), Vuoto(Campo("regola", 3)));
    }

    private static VoceIA? LeggiVoce(string voce)
    {
        var parti = voce.Split('|', 2).Select(p => p.Trim()).ToArray();
        if (parti.Length < 2 || parti[0].Length == 0 || parti[1].Length == 0) return null;
        return new VoceIA(parti[0], parti[1]);
    }

    private static string? Vuoto(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    // ---------- Salvataggio e storico ----------

    /// <summary>Registra la sessione, conta il tempo come conversazione e crea le carte scelte.</summary>
    public async Task<int> SalvaAsync(OpzioniSessioneIA o, string resoconto, ResocontoIA letto, int minuti, IEnumerable<NuovaCartaDati> carte)
    {
        var aggiunte = 0;
        foreach (var c in carte)
        {
            if (await studio.EsisteTestoAsync(c.Lingua, c.Testo)) continue;
            await studio.AggiungiCartaAsync(c);
            aggiunte++;
        }

        await studio.AggiungiTempoAsync(StudioService.Attivita.Conversazione, Math.Clamp(minuti, 1, 180) * 60);

        await using var db = await fabbrica.CreateDbContextAsync();
        db.SessioniIA.Add(new SessioneIA
        {
            Data = orologio.GetLocalNow().DateTime,
            Lingua = o.Lingua,
            Tipo = Etichetta(o.Tipo),
            Tema = o.Tema,
            Minuti = minuti,
            Errori = letto.Errori.Count,
            CarteAggiunte = aggiunte,
            Resoconto = resoconto,
        });
        await db.SaveChangesAsync();
        return aggiunte;
    }

    public async Task<List<SessioneIA>> StoricoAsync(int quante = 20)
    {
        await using var db = await fabbrica.CreateDbContextAsync();
        return await db.SessioniIA.OrderByDescending(s => s.Data).Take(quante).ToListAsync();
    }
}
