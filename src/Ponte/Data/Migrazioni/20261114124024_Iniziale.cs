using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ponte.Data.Migrazioni
{
    /// <inheritdoc />
    public partial class Iniziale : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Carte",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    Lingua = table.Column<string>(type: "TEXT", nullable: false),
                    Testo = table.Column<string>(type: "TEXT", nullable: false),
                    Traduzione = table.Column<string>(type: "TEXT", nullable: false),
                    Tipo = table.Column<string>(type: "TEXT", nullable: false),
                    Ponte = table.Column<string>(type: "TEXT", nullable: true),
                    Note = table.Column<string>(type: "TEXT", nullable: true),
                    DaUtente = table.Column<bool>(type: "INTEGER", nullable: false),
                    Mazzo = table.Column<string>(type: "TEXT", nullable: true),
                    Ordine = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Carte", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Giorni",
                columns: table => new
                {
                    Data = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Completato = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Giorni", x => x.Data);
                });

            migrationBuilder.CreateTable(
                name: "Impostazioni",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    LinguaAttiva = table.Column<string>(type: "TEXT", nullable: false),
                    NuovePerGiorno = table.Column<int>(type: "INTEGER", nullable: false),
                    RipassiManutenzione = table.Column<int>(type: "INTEGER", nullable: false),
                    LetturaAutomatica = table.Column<bool>(type: "INTEGER", nullable: false),
                    VelocitaVoce = table.Column<double>(type: "REAL", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Impostazioni", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Ripassi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    CartaId = table.Column<string>(type: "TEXT", nullable: false),
                    Lingua = table.Column<string>(type: "TEXT", nullable: false),
                    Giorno = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Quando = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Voto = table.Column<int>(type: "INTEGER", nullable: false),
                    Nuova = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Ripassi", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Stati",
                columns: table => new
                {
                    CartaId = table.Column<string>(type: "TEXT", nullable: false),
                    Ripetizioni = table.Column<int>(type: "INTEGER", nullable: false),
                    Intervallo = table.Column<int>(type: "INTEGER", nullable: false),
                    Facilita = table.Column<double>(type: "REAL", nullable: false),
                    Errori = table.Column<int>(type: "INTEGER", nullable: false),
                    Scadenza = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    UltimoRipasso = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    PrimaVolta = table.Column<DateOnly>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Stati", x => x.CartaId);
                    table.ForeignKey(
                        name: "FK_Stati_Carte_CartaId",
                        column: x => x.CartaId,
                        principalTable: "Carte",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Carte_Lingua",
                table: "Carte",
                column: "Lingua");

            migrationBuilder.CreateIndex(
                name: "IX_Ripassi_Giorno",
                table: "Ripassi",
                column: "Giorno");

            migrationBuilder.CreateIndex(
                name: "IX_Stati_Scadenza",
                table: "Stati",
                column: "Scadenza");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Giorni");

            migrationBuilder.DropTable(
                name: "Impostazioni");

            migrationBuilder.DropTable(
                name: "Ripassi");

            migrationBuilder.DropTable(
                name: "Stati");

            migrationBuilder.DropTable(
                name: "Carte");
        }
    }
}
