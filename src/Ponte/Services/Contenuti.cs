using System.Text.Json;

namespace Ponte.Services;

public record Risorsa(string Lingua, string Livello, string Tipo, string Nome, string Descrizione, string? Url);

/// <summary>Una battuta: o parla l'altra persona, o tocca a me con un compito in italiano.</summary>
public record Battuta(
    string? Partner,
    string? Compito,
    string? Risposta,
    string? Traduzione,
    List<string>? Alternative)
{
    public bool TocaAMe => Compito is not null;
}

public record Dialogo(string Id, string Lingua, string Titolo, string Livello, string Descrizione, List<Battuta> Battute);

/// <summary>
/// Risorse consigliate (Risorse/*.json), dialoghi per la conversazione simulata (Dialoghi/*.json) e testi da leggere (Letture/*.json).
/// Si rileggono a ogni richiesta: si possono modificare ad app aperta.
/// </summary>
public class Contenuti(IHostEnvironment ambiente)
{
    private static readonly JsonSerializerOptions Opzioni = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static readonly string[] Livelli = ["A1", "A2", "B1", "B2"];

    public List<Risorsa> Risorse() => Leggi<List<Risorsa>>("Risorse").SelectMany(x => x).ToList();

    public List<Dialogo> Dialoghi() => Leggi<Dialogo>("Dialoghi")
        .OrderBy(d => d.Lingua).ThenBy(d => d.Livello).ThenBy(d => d.Titolo)
        .ToList();

    /// <summary>I testi da leggere di Ponte e i classici (Letture/*.json).</summary>
    public List<Lettura> Letture() => Leggi<Lettura>("Letture").ToList();

    public static IEnumerable<T> LeggiCartella<T>(string cartella) =>
        Directory.Exists(cartella)
            ? Directory.GetFiles(cartella, "*.json").Order()
                .Select(f => JsonSerializer.Deserialize<T>(File.ReadAllText(f), Opzioni)
                    ?? throw new InvalidDataException($"{Path.GetFileName(f)} è vuoto."))
            : [];

    private IEnumerable<T> Leggi<T>(string sottocartella) =>
        LeggiCartella<T>(Path.Combine(ambiente.ContentRootPath, sottocartella));
}
