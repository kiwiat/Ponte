using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ponte.Data.Migrazioni
{
    /// <inheritdoc />
    public partial class DirezioniFsrsTempo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_Stati",
                table: "Stati");

            migrationBuilder.AddColumn<int>(
                name: "Direzione",
                table: "Stati",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<double>(
                name: "Difficolta",
                table: "Stati",
                type: "REAL",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<double>(
                name: "Stabilita",
                table: "Stati",
                type: "REAL",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<int>(
                name: "Direzione",
                table: "Ripassi",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Algoritmo",
                table: "Impostazioni",
                type: "TEXT",
                nullable: false,
                defaultValue: "fsrs");

            migrationBuilder.AddColumn<int>(
                name: "GiorniPerProduzione",
                table: "Impostazioni",
                type: "INTEGER",
                nullable: false,
                defaultValue: 7);

            migrationBuilder.AddColumn<int>(
                name: "MinutiShadowing",
                table: "Impostazioni",
                type: "INTEGER",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.AddColumn<int>(
                name: "NuoveAttivePerGiorno",
                table: "Impostazioni",
                type: "INTEGER",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.AddColumn<double>(
                name: "RitenzioneDesiderata",
                table: "Impostazioni",
                type: "REAL",
                nullable: false,
                defaultValue: 0.9);

            migrationBuilder.AddColumn<int>(
                name: "SecondiConversazione",
                table: "Giorni",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "SecondiShadowing",
                table: "Giorni",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "SecondiStudio",
                table: "Giorni",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Cloze",
                table: "Carte",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddPrimaryKey(
                name: "PK_Stati",
                table: "Stati",
                columns: new[] { "CartaId", "Direzione" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_Stati",
                table: "Stati");

            migrationBuilder.DropColumn(
                name: "Direzione",
                table: "Stati");

            migrationBuilder.DropColumn(
                name: "Difficolta",
                table: "Stati");

            migrationBuilder.DropColumn(
                name: "Stabilita",
                table: "Stati");

            migrationBuilder.DropColumn(
                name: "Direzione",
                table: "Ripassi");

            migrationBuilder.DropColumn(
                name: "Algoritmo",
                table: "Impostazioni");

            migrationBuilder.DropColumn(
                name: "GiorniPerProduzione",
                table: "Impostazioni");

            migrationBuilder.DropColumn(
                name: "MinutiShadowing",
                table: "Impostazioni");

            migrationBuilder.DropColumn(
                name: "NuoveAttivePerGiorno",
                table: "Impostazioni");

            migrationBuilder.DropColumn(
                name: "RitenzioneDesiderata",
                table: "Impostazioni");

            migrationBuilder.DropColumn(
                name: "SecondiConversazione",
                table: "Giorni");

            migrationBuilder.DropColumn(
                name: "SecondiShadowing",
                table: "Giorni");

            migrationBuilder.DropColumn(
                name: "SecondiStudio",
                table: "Giorni");

            migrationBuilder.DropColumn(
                name: "Cloze",
                table: "Carte");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Stati",
                table: "Stati",
                column: "CartaId");
        }
    }
}
