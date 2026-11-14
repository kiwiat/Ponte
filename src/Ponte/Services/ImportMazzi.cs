using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Ponte.Data;

namespace Ponte.Services;

public record FileMazzo(string Lingua, string Nome, List<CartaMazzo> Carte);

public record CartaMazzo(string Id, string Testo, string Traduzione, string? Tipo, string? Ponte, string? Note);

/// <summary>
/// Legge i mazzi JSON (Mazzi/*.json) e aggiorna le carte nel database.
/// I progressi restano: una carta si riconosce dal suo "id", quindi testo e traduzione si possono correggere a mano.
/// </summary>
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

        foreach (var (nome, mazzo) in mazzi)
        {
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
                carta.Tipo = c.Tipo?.ToLowerInvariant() == "frase" ? TipoCarta.Frase : TipoCarta.Parola;
                carta.Ponte = string.IsNullOrWhiteSpace(c.Ponte) ? null : c.Ponte.Trim();
                carta.Note = string.IsNullOrWhiteSpace(c.Note) ? null : c.Note.Trim();
                carta.Mazzo = nome;
                carta.Ordine = i;
                conteggio++;
            }
        }

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Mazzi caricati: {Carte} carte da {Mazzi} file", conteggio, mazzi.Count);
        return conteggio;
    }
}
