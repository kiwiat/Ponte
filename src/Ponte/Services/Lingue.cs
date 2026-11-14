namespace Ponte.Services;

public record Lingua(string Codice, string Nome, string Bandiera, string LinguaPonte);

public static class Lingue
{
    public static readonly Lingua Tedesco = new("de", "Tedesco", "🇩🇪", "inglese");
    public static readonly Lingua Francese = new("fr", "Francese", "🇫🇷", "italiano");

    public static IReadOnlyList<Lingua> Tutte { get; } = [Tedesco, Francese];

    public static Lingua Da(string codice) =>
        Tutte.FirstOrDefault(l => l.Codice == codice)
        ?? throw new ArgumentException($"Lingua sconosciuta: {codice}");

    public static string Altra(string codice) => codice == "de" ? "fr" : "de";
}
