using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ponte.Data.Migrazioni
{
    /// <inheritdoc />
    public partial class DestinazioneBackup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CartellaBackupScelta",
                table: "Impostazioni",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ModoBackup",
                table: "Impostazioni",
                type: "TEXT",
                nullable: false,
                defaultValue: "auto");

            migrationBuilder.AddColumn<string>(
                name: "RemotoRclone",
                table: "Impostazioni",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CartellaBackupScelta",
                table: "Impostazioni");

            migrationBuilder.DropColumn(
                name: "ModoBackup",
                table: "Impostazioni");

            migrationBuilder.DropColumn(
                name: "RemotoRclone",
                table: "Impostazioni");
        }
    }
}
