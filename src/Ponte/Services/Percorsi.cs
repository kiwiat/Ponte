namespace Ponte.Services;

/// <summary>Una cartella proposta per i backup: iCloud, Dropbox, un disco esterno…</summary>
public record CartellaSuggerita(string Nome, string Percorso);

/// <summary>
/// Dove stanno database, backup e mazzi. Le cartelle si possono cambiare in appsettings.json (sezione "Ponte").
/// </summary>
public class Percorsi
{
    public const string NomeCartellaCloud = "PonteBackup";

    public Percorsi(IConfiguration config, IHostEnvironment ambiente)
    {
        var radice = ambiente.ContentRootPath;

        CartellaDati = Path.GetFullPath(config["Ponte:CartellaDati"] is { Length: > 0 } dati
            ? dati
            : Path.Combine(radice, "..", "..", "dati"));
        CartellaMazzi = Path.GetFullPath(config["Ponte:CartellaMazzi"] is { Length: > 0 } mazzi
            ? mazzi
            : Path.Combine(radice, "Mazzi"));
        CartellaCloudConfigurata = config["Ponte:CartellaCloud"] is { Length: > 0 } cloud ? cloud : null;

        Directory.CreateDirectory(CartellaDati);
    }

    public string CartellaDati { get; }
    public string CartellaMazzi { get; }
    public string Database => Path.Combine(CartellaDati, "ponte.db");
    public string CartellaBackup => Path.Combine(CartellaDati, "backup");

    /// <summary>Ultimo allineamento di questo computer con i backup (vedi UltimoAllineamento).</summary>
    public string FileAllineamento => Path.Combine(CartellaDati, "sincronizzazione.json");

    /// <summary>Cartella dei backup fissata in appsettings.json: vince su tutto il resto in modalità automatica.</summary>
    public string? CartellaCloudConfigurata { get; }

    public static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    /// <summary>
    /// Cartella di Google Drive, come in LifeCore: Google Drive per desktop sul Mac ("Il mio Drive" o "My Drive"),
    /// oppure ~/GoogleDrive/PonteBackup su Linux, se esiste già e quindi qualcuno (rclone) la sincronizza.
    /// </summary>
    public static string? CartellaGoogleDrive(string home)
    {
        var cloudStorage = Path.Combine(home, "Library", "CloudStorage");
        if (Directory.Exists(cloudStorage))
        {
            var drive = Directory.GetDirectories(cloudStorage, "GoogleDrive-*")
                .SelectMany(account => new[] { "Il mio Drive", "My Drive" }.Select(d => Path.Combine(account, d)))
                .FirstOrDefault(Directory.Exists);
            if (drive is not null) return Path.Combine(drive, NomeCartellaCloud);
        }

        var rclone = Path.Combine(home, "GoogleDrive", NomeCartellaCloud);
        return Directory.Exists(rclone) ? rclone : null;
    }

    /// <summary>Cartelle adatte ai backup trovate su questo computer, ciascuna con dentro PonteBackup.</summary>
    public static List<CartellaSuggerita> CartelleSuggerite(string home)
    {
        var trovate = new List<CartellaSuggerita>();
        void Aggiungi(string nome, string cartella)
        {
            if (Directory.Exists(cartella)) trovate.Add(new CartellaSuggerita(nome, Path.Combine(cartella, NomeCartellaCloud)));
        }

        Aggiungi("iCloud Drive", Path.Combine(home, "Library", "Mobile Documents", "com~apple~CloudDocs"));

        var cloudStorage = Path.Combine(home, "Library", "CloudStorage");
        if (Directory.Exists(cloudStorage))
        {
            foreach (var c in Directory.GetDirectories(cloudStorage).Order())
            {
                var nome = Path.GetFileName(c);
                if (nome.StartsWith("GoogleDrive-", StringComparison.Ordinal)) continue; // già nella modalità automatica
                Aggiungi(nome.Split('-')[0], c);
            }
        }

        Aggiungi("Dropbox", Path.Combine(home, "Dropbox"));
        Aggiungi("OneDrive", Path.Combine(home, "OneDrive"));

        // Dischi esterni: /Volumes sul Mac, /media/<utente> e /mnt su Linux.
        foreach (var radice in new[] { "/Volumes", Path.Combine("/media", Environment.UserName), "/run/media/" + Environment.UserName, "/mnt" })
        {
            if (!Directory.Exists(radice)) continue;
            foreach (var disco in Directory.GetDirectories(radice).Order())
            {
                var nome = Path.GetFileName(disco);
                if (nome is "Macintosh HD" or "Recovery" or "Preboot" or "VM" or "Data" or "wsl") continue;
                Aggiungi($"Disco «{nome}»", disco);
            }
        }

        Aggiungi("Documenti", Path.Combine(home, "Documents"));
        Aggiungi("Documenti", Path.Combine(home, "Documenti"));
        return trovate;
    }
}
