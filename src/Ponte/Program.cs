using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Ponte.Components;
using Ponte.Data;
using Ponte.Services;

var italiano = new CultureInfo("it-IT");
CultureInfo.DefaultThreadCurrentCulture = italiano;
CultureInfo.DefaultThreadCurrentUICulture = italiano;

var builder = WebApplication.CreateBuilder(args);

var percorsi = new Percorsi(builder.Configuration, builder.Environment);
builder.Services.AddSingleton(percorsi);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDbContextFactory<PonteDb>(o => o.UseSqlite($"Data Source={percorsi.Database}"));
builder.Services.AddSingleton<ImportMazzi>();
builder.Services.AddSingleton<StudioService>();
builder.Services.AddSingleton<Rclone>();
builder.Services.AddSingleton<BackupService>();
builder.Services.AddSingleton<Contenuti>();
builder.Services.AddSingleton<EserciziInCorso>();
builder.Services.AddSingleton<SessioniIA>();
builder.Services.AddSingleton<Letture>();
builder.Services.AddHostedService<BackupAutomatico>();

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var app = builder.Build();

// Database aggiornato all'ultima versione e mazzi riletti dai file JSON a ogni avvio.
// Se la struttura cambia, prima si fa un backup: i progressi non si perdono mai per un aggiornamento.
await using (var db = await app.Services.GetRequiredService<IDbContextFactory<PonteDb>>().CreateDbContextAsync())
{
    var esistente = (await db.Database.GetAppliedMigrationsAsync()).Any();
    if (esistente && (await db.Database.GetPendingMigrationsAsync()).Any())
        await app.Services.GetRequiredService<BackupService>().BackupDiSicurezzaAsync("prima-aggiornamento");
    await db.Database.MigrateAsync();
}
await app.Services.GetRequiredService<ImportMazzi>().EseguiAsync(percorsi.CartellaMazzi);

if (!app.Environment.IsDevelopment())
    app.UseExceptionHandler("/Error", createScopeForErrors: true);

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
