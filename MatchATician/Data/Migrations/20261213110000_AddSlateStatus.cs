using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MatchATician.Data.Migrations
{
    public partial class AddSlateStatus : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "Slates",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "Status", table: "Slates");
        }
    }
}
