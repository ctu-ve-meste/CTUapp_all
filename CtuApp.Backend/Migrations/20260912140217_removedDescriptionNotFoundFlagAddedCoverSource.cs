using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CtuApp.Backend.Migrations
{
    /// <inheritdoc />
    public partial class removedDescriptionNotFoundFlagAddedCoverSource : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DescriptionNotFoundByBookDescriptionWorker",
                table: "books");

            migrationBuilder.AddColumn<string>(
                name: "CoverSource",
                table: "books",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CoverSource",
                table: "books");

            migrationBuilder.AddColumn<bool>(
                name: "DescriptionNotFoundByBookDescriptionWorker",
                table: "books",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }
    }
}
