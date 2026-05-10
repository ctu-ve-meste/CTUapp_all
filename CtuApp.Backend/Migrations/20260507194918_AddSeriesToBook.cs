using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CtuApp.Backend.Migrations
{
    /// <inheritdoc />
    public partial class AddSeriesToBook : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Series",
                table: "books",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Series",
                table: "books");
        }
    }
}
