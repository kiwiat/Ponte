using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ponte.Data.Migrazioni
{
    /// <inheritdoc />
    public partial class SessioniIAVerbiAscolto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Opzioni",
                table: "Carte",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "SessioniIA",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Data = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Lingua = table.Column<string>(type: "TEXT", nullable: false),
                    Tipo = table.Column<string>(type: "TEXT", nullable: false),
                    Tema = table.Column<string>(type: "TEXT", nullable: true),
                    Minuti = table.Column<int>(type: "INTEGER", nullable: false),
                    Errori = table.Column<int>(type: "INTEGER", nullable: false),
                    CarteAggiunte = table.Column<int>(type: "INTEGER", nullable: false),
                    Resoconto = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SessioniIA", x => x.Id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SessioniIA");

            migrationBuilder.DropColumn(
                name: "Opzioni",
                table: "Carte");
        }
    }
}
