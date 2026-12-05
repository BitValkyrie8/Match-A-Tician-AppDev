using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MatchATician.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPromiseEvidenceUrl : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "EvidenceUrl",
                table: "Promises",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EvidenceUrl",
                table: "Promises");
        }
    }
}
