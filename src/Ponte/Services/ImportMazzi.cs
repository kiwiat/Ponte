using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Ponte.Data;

namespace Ponte.Services;

public record FileMazzo(string Lingua, string Nome, List<CartaMazzo> Carte);

public record CartaMazzo(string Id, string Testo, string Traduzione, string? Tipo, string? Ponte, string? Note, string? Cloze, List<string>? Opzioni = null);

/// <summary>
/// Legge i mazzi JSON (Mazzi/*.json) e aggiorna le carte nel database.
/// I progressi restano: una carta si riconosce dal suo "id", quindi testo e traduzione si possono correggere a mano.
/// </summary>
/// <remarks>
/// Una serie può stare in più file numerati (de-parole-1.json, de-parole-2.json…): l'ordine continua da un file all'altro.
/// Le carte nuove arrivano per posizione nella serie, alternando le serie (frase 1, parola 1, frase 2…).
/// </remarks>
public class ImportMazzi(IDbContextFactory<PonteDb> fabbrica, ILogger<ImportMazzi> logger)
{
    private static readonly JsonSerializerOptions Opzioni = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static List<(string Mazzo, FileMazzo Contenuto)> Leggi(string cartella)
    {
        var mazzi = new List<(string, FileMazzo)>();
        var visti = new Dictionary<string, string>();

        foreach (var file in Directory.GetFiles(cartella, "*.json").Order())
        {
            var nome = Path.GetFileNameWithoutExtension(file);
            var mazzo = JsonSerializer.Deserialize<FileMazzo>(File.ReadAllText(file), Opzioni)
                ?? throw new InvalidDataException($"{nome}.json è vuoto.");

            _ = Lingue.Da(mazzo.Lingua);

            foreach (var c in mazzo.Carte)
            {
                if (string.IsNullOrWhiteSpace(c.Id) || string.IsNullOrWhiteSpace(c.Testo) || string.IsNullOrWhiteSpace(c.Traduzione))
                    throw new InvalidDataException($"{nome}.json: ogni carta deve avere id, testo e traduzione ({c.Id}).");
                if (c.Tipo?.ToLowerInvariant() == "verbo"
                    && (string.IsNullOrWhiteSpace(c.Cloze) || c.Opzioni is not { Count: >= 2 } || !c.Opzioni.Contains(c.Cloze)))
                    throw new InvalidDataException($"{nome}.json: la carta {c.Id} è di tipo verbo: servono \"cloze\" e almeno due \"opzioni\" che lo contengano.");
                if (c.Tipo?.ToLowerInvariant() == "articolo" && string.IsNullOrWhiteSpace(c.Cloze))
                    throw new InvalidDataException($"{nome}.json: la carta {c.Id} è di tipo articolo ma non dice quale parola nascondere (\"cloze\").");
                if (!visti.TryAdd(c.Id, nome))
                    throw new InvalidDataException($"L'id \"{c.Id}\" è sia in {visti[c.Id]}.json sia in {nome}.json.");
            }

            mazzi.Add((nome, mazzo));
        }

        return mazzi;
    }

    public async Task<int> EseguiAsync(string cartella, CancellationToken ct = default)
    {
        if (!Directory.Exists(cartella))
        {
            logger.LogWarning("Cartella dei mazzi non trovata: {Cartella}", cartella);
            return 0;
        }

        var mazzi = Leggi(cartella);
        await using var db = await fabbrica.CreateDbContextAsync(ct);
        var esistenti = await db.Carte.Where(c => !c.DaUtente).ToDictionaryAsync(c => c.Id, ct);
        var conteggio = 0;

        var posizioni = new Dictionary<string, int>();

        foreach (var (nome, mazzo) in mazzi.OrderBy(m => Serie(m.Mazzo)).ThenBy(m => NumeroFile(m.Mazzo)))
        {
            var serie = Serie(nome);
            var inizio = posizioni.GetValueOrDefault(serie);
            posizioni[serie] = inizio + mazzo.Carte.Count;

            for (var i = 0; i < mazzo.Carte.Count; i++)
            {
                var c = mazzo.Carte[i];

                if (!esistenti.TryGetValue(c.Id, out var carta))
                {
                    carta = new Carta { Id = c.Id, Lingua = mazzo.Lingua, Testo = c.Testo, Traduzione = c.Traduzione };
                    db.Carte.Add(carta);
                }

                carta.Lingua = mazzo.Lingua;
                carta.Testo = c.Testo.Trim();
                carta.Traduzione = c.Traduzione.Trim();
                carta.Tipo = c.Tipo?.ToLowerInvariant() switch
                {
                    "frase" => TipoCarta.Frase,
                    "articolo" => TipoCarta.Articolo,
                    "genere" => TipoCarta.Genere,
                    "verbo" => TipoCarta.Verbo,
                    _ => TipoCarta.Parola,
                };
                carta.Ponte = string.IsNullOrWhiteSpace(c.Ponte) ? null : c.Ponte.Trim();
                carta.Note = string.IsNullOrWhiteSpace(c.Note) ? null : c.Note.Trim();
                carta.Cloze = string.IsNullOrWhiteSpace(c.Cloze) ? null : c.Cloze.Trim();
                carta.Opzioni = c.Opzioni is { Count: > 0 } o ? string.Join("|", o.Select(x => x.Trim())) : null;
                // Nelle carte di genere la parola da indovinare è l'articolo: "die Zeitung" → "die".
                if (carta.Tipo == TipoCarta.Genere) carta.Cloze ??= carta.Testo.Split(' ')[0];
                carta.Mazzo = nome;
                carta.Ordine = inizio + i;
                conteggio++;
            }
        }

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Mazzi caricati: {Carte} carte da {Mazzi} file", conteggio, mazzi.Count);
        return conteggio;
    }

    /// <summary>"de-parole-2" → "de-parole".</summary>
    public static string Serie(string mazzo) => System.Text.RegularExpressions.Regex.Replace(mazzo, @"-\d+$", "");

    private static int NumeroFile(string mazzo) =>
        System.Text.RegularExpressions.Regex.Match(mazzo, @"-(\d+)$") is { Success: true } m ? int.Parse(m.Groups[1].Value) : 0;
}
