using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace CtuApp.Backend.Migrations
{
    /// <inheritdoc />
    public partial class SecuritySessionVersionAndTransferLifecycle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Dosud vydané přenosové kódy se zneplatní: mohou být duplicitní (několik kódů na zařízení)
            // a nově je kód vázaný na existující identitu jednoznačně.
            migrationBuilder.Sql("DELETE FROM transfer_codes;");

            migrationBuilder.DropIndex(
                name: "IX_transfer_codes_DeviceId",
                table: "transfer_codes");

            migrationBuilder.AlterColumn<string>(
                name: "DeviceId",
                table: "transfer_codes",
                type: "character varying(50)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AddColumn<string>(
                name: "SessionVersion",
                table: "DeviceCredentials",
                type: "text",
                nullable: false,
                defaultValue: "");

            // Každá existující identita dostane vlastní náhodnou verzi relace. Dosud vydané tokeny (bez claimu "sv")
            // tím přestanou platit; legitimní klient si nový token vezme registrací se svým DeviceSecret.
            migrationBuilder.Sql("UPDATE \"DeviceCredentials\" SET \"SessionVersion\" = replace(gen_random_uuid()::text, '-', '');");

            migrationBuilder.AddUniqueConstraint(
                name: "AK_DeviceCredentials_DeviceId",
                table: "DeviceCredentials",
                column: "DeviceId");

            migrationBuilder.CreateTable(
                name: "transfer_claims",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DeviceId = table.Column<string>(type: "character varying(50)", nullable: false),
                    CodeHash = table.Column<string>(type: "text", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_transfer_claims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_transfer_claims_DeviceCredentials_DeviceId",
                        column: x => x.DeviceId,
                        principalTable: "DeviceCredentials",
                        principalColumn: "DeviceId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_transfer_codes_DeviceId",
                table: "transfer_codes",
                column: "DeviceId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_transfer_codes_ExpiresAt",
                table: "transfer_codes",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_transfer_claims_CodeHash",
                table: "transfer_claims",
                column: "CodeHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_transfer_claims_DeviceId",
                table: "transfer_claims",
                column: "DeviceId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_transfer_claims_ExpiresAt",
                table: "transfer_claims",
                column: "ExpiresAt");

            migrationBuilder.AddForeignKey(
                name: "FK_transfer_codes_DeviceCredentials_DeviceId",
                table: "transfer_codes",
                column: "DeviceId",
                principalTable: "DeviceCredentials",
                principalColumn: "DeviceId",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_transfer_codes_DeviceCredentials_DeviceId",
                table: "transfer_codes");

            migrationBuilder.DropTable(
                name: "transfer_claims");

            migrationBuilder.DropIndex(
                name: "IX_transfer_codes_DeviceId",
                table: "transfer_codes");

            migrationBuilder.DropIndex(
                name: "IX_transfer_codes_ExpiresAt",
                table: "transfer_codes");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_DeviceCredentials_DeviceId",
                table: "DeviceCredentials");

            migrationBuilder.DropColumn(
                name: "SessionVersion",
                table: "DeviceCredentials");

            migrationBuilder.AlterColumn<string>(
                name: "DeviceId",
                table: "transfer_codes",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(50)");

            migrationBuilder.CreateIndex(
                name: "IX_transfer_codes_DeviceId",
                table: "transfer_codes",
                column: "DeviceId");
        }
    }
}
