using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MatchATician.Data.Migrations
{
    /// <inheritdoc />
    public partial class AdminPortalForm : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "Platforms",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "IntegrityNotes",
                table: "Candidates",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "Platforms");

            migrationBuilder.DropColumn(
                name: "IntegrityNotes",
                table: "Candidates");
        }
    }
}
