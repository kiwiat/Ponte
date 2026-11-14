using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Ponte.Data;

namespace Ponte.Services;

/// <summary>Una parola o espressione difficile del testo, con la traduzione e, se c'è, il ponte.</summary>
public record VoceGlossario(string Parola, string Traduzione, string? Ponte = null);

/// <summary>
/// Una domanda di comprensione. Tipo: "vf" (Risposta "V" o "F"), "scelta" (Risposta = l'opzione giusta),
/// "aperta" (Risposta = risposta modello). Perche: la spiegazione in italiano, mostrata dopo la correzione.
/// </summary>
public record Domanda(string Tipo, string Testo, string Risposta, List<string>? Opzioni = null, string? Perche = null)
{
    public const string VeroFalso = "vf";
    public const string Scelta = "scelta";
    public const string Aperta = "aperta";
}

/// <summary>
/// Un testo da leggere. Origine: "ponte" (scritto per Ponte), "classico" (pubblico dominio) o "tuo" (portato da me).
/// Versi: una poesia o una favola in versi; nei paragrafi gli a capo separano i versi, letti uno alla volta.
/// </summary>
public record Lettura(
    string Id,
    string Lingua,
    string Livello,
    string Titolo,
    string Descrizione,
    List<string> Paragrafi,
    List<VoceGlossario> Glossario,
    List<Domanda> Domande,
    string? Autore = null,
    string? Fonte = null,
    string Origine = "ponte",
    bool Versi = false)
{
    public int Parole => Paragrafi.Sum(p => p.Split([' ', '\n'], StringSplitOptions.RemoveEmptyEntries).Length);

    /// <summary>Minuti di lettura, a passo da studente (circa 100 parole al minuto).</summary>
    public int Minuti => Math.Max(1, (int)Math.Round(Parole / 100.0));
}

/// <summary>Come è andata con un testo: quante volte l'ho finito e il risultato migliore.</summary>
public record EsitoLettura(int Volte, int Giuste, int Domande, DateTime Ultima);

/// <summary>Una lettura a metà: le risposte date finora, se l'ho già corretta e come ho valutato le domande aperte.</summary>
public record StatoLettura(string TestoId, Dictionary<int, string> Risposte, Dictionary<int, bool> Autovalutate, bool Corretta, int Secondi);

public enum ModoLetturaIA { MioTesto, Scrivimelo }

/// <summary>Un testo portato a metà: il prompt è pronto, manca il quiz dell'IA.</summary>
public record StatoLetturaIA(ModoLetturaIA Modo, string Lingua, string Livello, string? Testo, string? Titolo, string? Fonte, string? Tema, string Prompt);

/// <summary>Il quiz incollato, letto da Ponte. Scartate: righe che sembravano domande ma non si capivano.</summary>
public record QuizLetto(
    bool Trovato,
    string? Lingua,
    string? Titolo,
    string? Livello,
    List<string> Paragrafi,
    List<VoceGlossario> Glossario,
    List<Domanda> Domande,
    int Scartate);

/// <summary>
/// Testi da leggere con domande di comprensione: quelli di Ponte e i classici (Letture/*.json)
/// e quelli che porto io, con il quiz preparato da un'IA esterna via copia e incolla.
/// </summary>
public class Letture(Contenuti contenuti, IDbContextFactory<PonteDb> fabbrica, TimeProvider orologio)
{
    public const int MassimoCaratteri = 8000;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<List<Lettura>> TutteAsync()
    {
        var tuoi = await TuoiAsync();
        return contenuti.Letture().Concat(tuoi)
            .OrderBy(l => l.Lingua).ThenBy(l => Array.IndexOf(Contenuti.Livelli, l.Livello)).ThenBy(l => l.Titolo)
            .ToList();
    }

    public async Task<Lettura?> TrovaAsync(string id) =>
        contenuti.Letture().FirstOrDefault(l => l.Id == id) ?? (await TuoiAsync()).FirstOrDefault(l => l.Id == id);

    private async Task<List<Lettura>> TuoiAsync()
    {
        await using var db = await fabbrica.CreateDbContextAsync();
        var righe = await db.TestiTuoi.AsNoTracking().OrderByDescending(t => t.Creato).ToListAsync();
        return righe.Select(r => JsonSerializer.Deserialize<Lettura>(r.Json, Json)).OfType<Lettura>().ToList();
    }

    public async Task<string> SalvaTuoAsync(Lettura lettura)
    {
        var id = $"tuo-{Guid.NewGuid():N}"[..12];
        var l = lettura with { Id = id, Origine = "tuo" };
        await using var db = await fabbrica.CreateDbContextAsync();
        db.TestiTuoi.Add(new TestoTuo
        {
            Id = id,
            Lingua = l.Lingua,
            Titolo = l.Titolo,
            Json = JsonSerializer.Serialize(l, Json),
            Creato = orologio.GetLocalNow().DateTime,
        });
        await db.SaveChangesAsync();
        return id;
    }

    public async Task EliminaTuoAsync(string id)
    {
        await using var db = await fabbrica.CreateDbContextAsync();
        await db.TestiTuoi.Where(t => t.Id == id).ExecuteDeleteAsync();
    }

    public async Task RegistraAsync(Lettura l, int giuste, int secondi)
    {
        await using var db = await fabbrica.CreateDbContextAsync();
        db.LettureFatte.Add(new LetturaFatta
        {
            TestoId = l.Id,
            Lingua = l.Lingua,
            Data = orologio.GetLocalNow().DateTime,
            Giuste = giuste,
            Domande = l.Domande.Count,
            Secondi = Math.Clamp(secondi, 0, 3 * 3600),
        });
        await db.SaveChangesAsync();
    }

    /// <summary>Per ogni testo letto: volte, risultato migliore e ultima lettura.</summary>
    public async Task<Dictionary<string, EsitoLettura>> EsitiAsync()
    {
        await using var db = await fabbrica.CreateDbContextAsync();
        var tutte = await db.LettureFatte.AsNoTracking().ToListAsync();
        return tutte.GroupBy(l => l.TestoId).ToDictionary(g => g.Key, g =>
        {
            var migliore = g.OrderByDescending(l => l.Domande == 0 ? 1 : (double)l.Giuste / l.Domande).First();
            return new EsitoLettura(g.Count(), migliore.Giuste, migliore.Domande, g.Max(l => l.Data));
        });
    }

    // ---------- Correzione ----------

    /// <summary>
    /// Giusta o sbagliata. Per le aperte non c'è un giudizio sicuro: decide la somiglianza con la risposta modello
    /// (almeno metà delle parole) finché non scelgo io.
    /// </summary>
    public static bool Giusta(Domanda d, string? risposta, bool? autovalutata = null)
    {
        if (string.IsNullOrWhiteSpace(risposta)) return false;
        return d.Tipo switch
        {
            Domanda.VeroFalso => string.Equals(risposta.Trim(), d.Risposta, StringComparison.OrdinalIgnoreCase),
            Domanda.Scelta => risposta.Trim() == d.Risposta.Trim(),
            _ => autovalutata ?? Completamento.Somiglianza(risposta, d.Risposta) >= 50,
        };
    }

    // ---------- Testo diviso in frasi (per la lettura ad alta voce, una frase alla volta) ----------

    private static readonly Regex FineFrase = new(@"(?<=[.!?…»“""])\s+(?=[„«»""“A-ZÀ-ÖØ-Þ¿¡—–-])");

    public static List<string> Frasi(string paragrafo, bool versi = false) =>
        (versi ? paragrafo.Trim().Split('\n') : FineFrase.Split(paragrafo.Trim())).Select(f => f.Trim()).Where(f => f.Length > 0).ToList();

    /// <summary>Paragrafi da un testo incollato: le righe vuote separano i paragrafi, gli a capo singoli si uniscono.</summary>
    public static List<string> Paragrafi(string testo) =>
        Regex.Split(testo.Replace("\r", "").Trim(), @"\n\s*\n")
            .Select(p => Regex.Replace(p, @"\s*\n\s*", " ").Trim())
            .Where(p => p.Length > 0)
            .ToList();

    /// <summary>Le parole del paragrafo che il riconoscimento vocale non ha sentito (per segnarle nel testo).</summary>
    public static HashSet<string> NonSentite(string paragrafo, string riconosciuto)
    {
        var sentite = Parole(riconosciuto).ToHashSet();
        return Parole(paragrafo).Where(p => !sentite.Contains(p)).ToHashSet();
    }

    public static IEnumerable<string> Parole(string testo) =>
        Regex.Split(Completamento.Normalizza(testo), @"[^\p{L}\p{N}]+").Where(p => p.Length > 0);

    // ---------- Prompt per l'IA ----------

    public static string Prompt(StatoLetturaIA s)
    {
        var lingua = Lingue.Da(s.Lingua);
        var nome = lingua.Nome.ToLowerInvariant();
        var sb = new StringBuilder();

        sb.AppendLine($"Sto imparando il {nome} con la mia app, Ponte. Sono italiano e parlo anche inglese.");
        sb.AppendLine();
        if (s.Modo == ModoLetturaIA.Scrivimelo)
        {
            var parole = s.Livello switch { "A1" => "80-150", "A2" => "150-220", "B1" => "220-320", _ => "300-400" };
            sb.AppendLine($"Scrivimi un testo originale in {nome} di livello {s.Livello} (circa {parole} parole) su questo tema: {s.Tema}.");
            sb.AppendLine("Lingua naturale e attuale, parole frequenti per il livello, frasi chiare; un po' di dialogo se ci sta bene. Dividi il testo in 3-6 paragrafi.");
            sb.AppendLine("Poi preparami un quiz di comprensione su quel testo.");
        }
        else
        {
            sb.AppendLine($"Questo è un testo in {nome} che voglio leggere (il mio livello stimato è {s.Livello}). Preparami un quiz di comprensione.");
            sb.AppendLine("Non riscrivere il testo: Ponte lo ha già.");
            sb.AppendLine();
            sb.AppendLine("<<<TESTO");
            sb.AppendLine(s.Testo?.Trim());
            sb.AppendLine("TESTO>>>");
        }

        sb.AppendLine();
        sb.AppendLine("IL QUIZ");
        sb.AppendLine($"- 6 domande in {nome}, semplici, sul contenuto del testo e nell'ordine del testo: 2 vero/falso, 3 a scelta multipla con 3 opzioni (una sola giusta), 1 domanda aperta con una risposta modello breve.");
        sb.AppendLine("- Per ogni domanda, dopo \"perché:\", una spiegazione breve in italiano che indica la parte del testo dove si trova la risposta.");
        sb.AppendLine($"- Glossario: 6-10 parole o espressioni del testo difficili per il mio livello, con la traduzione italiana{(lingua.Codice == "de" ? "; i nomi con l'articolo (der/die/das); dopo \"|\" la parola inglese simile, se c'è" : "; dopo \"|\" la parola italiana simile, se aiuta")}.");
        sb.AppendLine();
        sb.AppendLine("Rispondi SOLO con il blocco qui sotto, come testo semplice (niente markdown, niente grassetti), esattamente in questo formato: servirà a importarlo nella mia app.");
        sb.AppendLine();
        sb.AppendLine("=== PONTE QUIZ ===");
        sb.AppendLine($"LINGUA: {lingua.Codice}");
        sb.AppendLine($"TITOLO: <un titolo breve in {nome}>");
        sb.AppendLine("LIVELLO: <A1, A2, B1 o B2: il livello del testo>");
        if (s.Modo == ModoLetturaIA.Scrivimelo)
        {
            sb.AppendLine("TESTO:");
            sb.AppendLine("<il testo, con una riga vuota tra un paragrafo e l'altro>");
        }
        sb.AppendLine("GLOSSARIO:");
        sb.AppendLine($"- <parola o espressione in {nome}> = <traduzione italiana> | <parola simile, facoltativa>");
        sb.AppendLine("DOMANDE:");
        sb.AppendLine("V/F: <affermazione sul testo> => <V oppure F> | perché: <spiegazione>");
        sb.AppendLine("SCELTA: <domanda> | <opzione> | <opzione giusta>* | <opzione> | perché: <spiegazione>");
        sb.AppendLine("APERTA: <domanda> => <risposta modello> | perché: <spiegazione>");
        sb.AppendLine("=== FINE QUIZ ===");
        sb.AppendLine();
        sb.Append("Nelle domande a scelta segna con * l'opzione giusta e cambia la sua posizione da una domanda all'altra. Una domanda per riga.");
        return sb.ToString();
    }

    // ---------- Lettura del quiz incollato ----------

    private static readonly Regex Markdown = new(@"\*\*|__|`");
    private static readonly Regex Punto = new(@"^([-•]|\d+[.)])\s*");
    private static readonly Regex Freccia = new(@"\s*(?:=>|->|→)\s*");

    /// <summary>
    /// Legge il quiz incollato. Tollerante: testo prima e dopo i delimitatori, grassetti, punti elenco,
    /// sezioni in ordine sparso, V/F scritto in vari modi. Le domande si riconoscono dal prefisso.
    /// </summary>
    public static QuizLetto LeggiQuiz(string incollato)
    {
        string? lingua = null, titolo = null, livello = null, sezione = null;
        var trovato = false;
        var righeTesto = new List<string>();
        var glossario = new List<VoceGlossario>();
        var domande = new List<Domanda>();
        var scartate = 0;

        foreach (var grezza in incollato.Replace("\r", "").Split('\n'))
        {
            var riga = Markdown.Replace(grezza, "").Trim();
            var maiuscola = riga.ToUpperInvariant();

            if (maiuscola.Contains("PONTE QUIZ")) { trovato = true; sezione = null; continue; }
            if (maiuscola.Contains("FINE QUIZ")) { sezione = null; continue; }

            var titoloSezione = maiuscola.TrimEnd(':').Trim();
            if (titoloSezione is "TESTO" or "GLOSSARIO" or "DOMANDE") { sezione = titoloSezione; trovato = true; continue; }

            // Nel testo si tiene tutto (anche le righe vuote: separano i paragrafi) fino alla sezione successiva.
            if (sezione == "TESTO" && !EDomanda(riga)) { righeTesto.Add(riga); continue; }
            if (riga.Length == 0) continue;

            var campo = Regex.Match(riga, @"^(LINGUA|TITOLO|LIVELLO)\s*:\s*(.*)$", RegexOptions.IgnoreCase);
            if (campo.Success)
            {
                var valore = campo.Groups[2].Value.Trim();
                switch (campo.Groups[1].Value.ToUpperInvariant())
                {
                    case "LINGUA": lingua = valore.ToLowerInvariant(); break;
                    case "TITOLO": titolo = valore; break;
                    case "LIVELLO": livello = Contenuti.Livelli.FirstOrDefault(l => valore.ToUpperInvariant().Contains(l)); break;
                }
                trovato = true;
                continue;
            }

            var voce = Punto.Replace(riga, "").Trim();
            if (voce.StartsWith('<')) continue; // il segnaposto del formato, ricopiato

            if (EDomanda(voce))
            {
                if (LeggiDomanda(voce) is { } d) domande.Add(d); else scartate++;
                continue;
            }

            if (sezione == "GLOSSARIO" && LeggiGlossario(voce) is { } g) glossario.Add(g);
        }

        var paragrafi = Paragrafi(string.Join('\n', righeTesto));
        return new QuizLetto(trovato, lingua, titolo, livello, paragrafi, glossario, domande, scartate);
    }

    private static bool EDomanda(string riga) =>
        Regex.IsMatch(Punto.Replace(riga, ""), @"^(V\s*/\s*F|VF|VERO\s*/\s*FALSO|SCELTA|APERTA)\s*:", RegexOptions.IgnoreCase);

    private static Domanda? LeggiDomanda(string voce)
    {
        var dueP = voce.IndexOf(':');
        var tipo = voce[..dueP].ToUpperInvariant().Replace(" ", "");
        var resto = voce[(dueP + 1)..].Trim();

        // "| perché: …" in fondo, per tutti i tipi.
        string? perche = null;
        var m = Regex.Match(resto, @"\|\s*perch[eéè]\s*:\s*(.*)$", RegexOptions.IgnoreCase);
        if (m.Success)
        {
            perche = m.Groups[1].Value.Trim();
            resto = resto[..m.Index].Trim();
        }
        if (perche?.Length == 0) perche = null;

        if (tipo == "SCELTA")
        {
            var parti = resto.Split('|').Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
            if (parti.Count < 3) return null;
            var opzioni = new List<string>();
            string? giusta = null;
            foreach (var p in parti.Skip(1))
            {
                var segnata = p.EndsWith('*') || p.StartsWith('*') || p.EndsWith("✓") || p.EndsWith("(x)", StringComparison.OrdinalIgnoreCase);
                var pulita = Regex.Replace(p, @"^\*|\*$|✓$|\(x\)$", "", RegexOptions.IgnoreCase).Trim();
                if (pulita.Length == 0) continue;
                opzioni.Add(pulita);
                if (segnata) giusta ??= pulita;
            }
            if (giusta is null || opzioni.Count < 2) return null;
            return new Domanda(Domanda.Scelta, parti[0], giusta, opzioni, perche);
        }

        var pezzi = Freccia.Split(resto, 2);
        if (pezzi.Length < 2 || pezzi[0].Length == 0 || pezzi[1].Trim().Length == 0) return null;
        var testo = pezzi[0].Trim();
        var risposta = pezzi[1].Trim();

        if (tipo == "APERTA") return new Domanda(Domanda.Aperta, testo, risposta, null, perche);

        var vf = Regex.Match(risposta, @"^\W*(\w+)").Groups[1].Value.ToUpperInvariant();
        string? valore = vf switch
        {
            "V" or "VERO" or "TRUE" or "T" or "R" or "RICHTIG" or "WAHR" or "VRAI" => "V",
            "F" or "FALSO" or "FALSE" or "FALSCH" or "FAUX" => "F",
            _ => null,
        };
        return valore is null ? null : new Domanda(Domanda.VeroFalso, testo, valore, null, perche);
    }

    private static VoceGlossario? LeggiGlossario(string voce)
    {
        string parola, resto;
        var uguale = voce.IndexOf('=');
        if (uguale > 0)
        {
            parola = voce[..uguale].Trim();
            resto = voce[(uguale + 1)..];
        }
        else
        {
            var parti = voce.Split('|', 2);
            if (parti.Length < 2) return null;
            parola = parti[0].Trim();
            resto = parti[1];
        }
        var traduzione = resto.Split('|', 2);
        var t = traduzione[0].Trim();
        var ponte = traduzione.Length > 1 ? traduzione[1].Trim() : null;
        if (parola.Length == 0 || t.Length == 0) return null;
        return new VoceGlossario(parola, t, string.IsNullOrWhiteSpace(ponte) ? null : ponte);
    }
}
