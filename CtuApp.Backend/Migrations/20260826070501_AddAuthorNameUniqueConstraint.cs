using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CtuApp.Backend.Migrations
{
    /// <inheritdoc />
    public partial class AddAuthorNameUniqueConstraint : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Nejdřív smažeme případné duplicitní autory (zůstane vždy ten s nejmenším ID)
            migrationBuilder.Sql(@"
                DELETE FROM authors a
                USING authors b
                WHERE a.""Name"" = b.""Name"" AND a.""Id"" > b.""Id"";
            ");

            // 2. Až potom EF Core vytvoří unikátní index (tohle už ti EF vygenerovalo samo)
            migrationBuilder.CreateIndex(
                name: "IX_authors_Name_Unique",
                table: "authors",
                column: "Name",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_authors_Name_Unique",
                table: "authors");
        }
    }
}
