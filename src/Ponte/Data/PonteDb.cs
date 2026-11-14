using Microsoft.EntityFrameworkCore;

namespace Ponte.Data;

public class PonteDb(DbContextOptions<PonteDb> options) : DbContext(options)
{
    public DbSet<Carta> Carte => Set<Carta>();
    public DbSet<StatoCarta> Stati => Set<StatoCarta>();
    public DbSet<Ripasso> Ripassi => Set<Ripasso>();
    public DbSet<GiornoStudio> Giorni => Set<GiornoStudio>();
    public DbSet<Impostazioni> Impostazioni => Set<Impostazioni>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Carta>(e =>
        {
            e.HasKey(c => c.Id);
            e.HasIndex(c => c.Lingua);
            e.Property(c => c.Tipo).HasConversion<string>();
            e.HasOne(c => c.Stato).WithOne()
                .HasForeignKey<StatoCarta>(s => s.CartaId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<StatoCarta>(e =>
        {
            e.HasKey(s => s.CartaId);
            e.HasIndex(s => s.Scadenza);
        });

        b.Entity<Ripasso>().HasIndex(r => r.Giorno);
        b.Entity<GiornoStudio>().HasKey(g => g.Data);
    }
}
