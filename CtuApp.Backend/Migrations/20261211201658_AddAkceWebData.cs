using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CtuApp.Backend.Migrations
{
    /// <inheritdoc />
    public partial class AddAkceWebData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ProDeti",
                table: "Akce",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ProDospele",
                table: "Akce",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProKoho",
                table: "Akce",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Slug",
                table: "Akce",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Vstupne",
                table: "Akce",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Zdarma",
                table: "Akce",
                type: "boolean",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Akce_Slug",
                table: "Akce",
                column: "Slug",
                unique: true,
                filter: "\"Slug\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Akce_Slug",
                table: "Akce");

            migrationBuilder.DropColumn(
                name: "ProDeti",
                table: "Akce");

            migrationBuilder.DropColumn(
                name: "ProDospele",
                table: "Akce");

            migrationBuilder.DropColumn(
                name: "ProKoho",
                table: "Akce");

            migrationBuilder.DropColumn(
                name: "Slug",
                table: "Akce");

            migrationBuilder.DropColumn(
                name: "Vstupne",
                table: "Akce");

            migrationBuilder.DropColumn(
                name: "Zdarma",
                table: "Akce");
        }
    }
}
