using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CtuApp.Backend.Migrations
{
    /// <inheritdoc />
    public partial class AddDescriptionNotFoundFlag : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "DescriptionNotFoundByBookDescriptionWorker",
                table: "books",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DescriptionNotFoundByBookDescriptionWorker",
                table: "books");
        }
    }
}
