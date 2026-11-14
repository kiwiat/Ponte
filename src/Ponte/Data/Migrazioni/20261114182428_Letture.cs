using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ponte.Data.Migrazioni
{
    /// <inheritdoc />
    public partial class Letture : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LettureFatte",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TestoId = table.Column<string>(type: "TEXT", nullable: false),
                    Lingua = table.Column<string>(type: "TEXT", nullable: false),
                    Data = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Giuste = table.Column<int>(type: "INTEGER", nullable: false),
                    Domande = table.Column<int>(type: "INTEGER", nullable: false),
                    Secondi = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LettureFatte", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TestiTuoi",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    Lingua = table.Column<string>(type: "TEXT", nullable: false),
                    Titolo = table.Column<string>(type: "TEXT", nullable: false),
                    Json = table.Column<string>(type: "TEXT", nullable: false),
                    Creato = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TestiTuoi", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LettureFatte_TestoId",
                table: "LettureFatte",
                column: "TestoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LettureFatte");

            migrationBuilder.DropTable(
                name: "TestiTuoi");
        }
    }
}
