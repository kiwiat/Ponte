namespace Ponte.Services;

/// <summary>
/// Dove stanno database, backup e mazzi. Tutto si può cambiare in appsettings.json (sezione "Ponte").
/// </summary>
public class Percorsi
{
    public const string NomeCartellaCloud = "PonteBackup";

    private readonly string? cartellaCloudConfigurata;

    public Percorsi(IConfiguration config, IHostEnvironment ambiente)
    {
        var radice = ambiente.ContentRootPath;

        CartellaDati = Path.GetFullPath(config["Ponte:CartellaDati"] is { Length: > 0 } dati
            ? dati
            : Path.Combine(radice, "..", "..", "dati"));
        CartellaMazzi = Path.GetFullPath(config["Ponte:CartellaMazzi"] is { Length: > 0 } mazzi
            ? mazzi
            : Path.Combine(radice, "Mazzi"));
        cartellaCloudConfigurata = config["Ponte:CartellaCloud"];

        Directory.CreateDirectory(CartellaDati);
    }

    public string CartellaDati { get; }
    public string CartellaMazzi { get; }
    public string Database => Path.Combine(CartellaDati, "ponte.db");
    public string CartellaBackup => Path.Combine(CartellaDati, "backup");

    /// <summary>
    /// Cartella su Google Drive per le copie dei backup, o null se Drive non c'è.
    /// Cercata a ogni chiamata: Drive può essere installato ad app avviata.
    /// </summary>
    public string? CartellaCloud =>
        !string.IsNullOrWhiteSpace(cartellaCloudConfigurata)
            ? cartellaCloudConfigurata
            : CartellaCloudPredefinita(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

    /// <summary>
    /// Come in LifeCore: macOS con Google Drive per desktop ("Il mio Drive" o "My Drive"),
    /// oppure ~/GoogleDrive sincronizzata con rclone su Linux (se esiste già).
    /// </summary>
    public static string? CartellaCloudPredefinita(string home)
    {
        var cloudStorage = Path.Combine(home, "Library", "CloudStorage");

        if (Directory.Exists(cloudStorage))
        {
            var drive = Directory.GetDirectories(cloudStorage, "GoogleDrive-*")
                .SelectMany(account => new[] { "Il mio Drive", "My Drive" }.Select(d => Path.Combine(account, d)))
                .FirstOrDefault(Directory.Exists);

            if (drive is not null)
                return Path.Combine(drive, NomeCartellaCloud);
        }

        var rclone = Path.Combine(home, "GoogleDrive", NomeCartellaCloud);
        return Directory.Exists(rclone) ? rclone : null;
    }
}
