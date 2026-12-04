using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AccountsLens.Application.Migrations
{
    /// <inheritdoc />
    public partial class AddAccountNote : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "note",
                table: "vault_accounts",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "note",
                table: "vault_accounts");
        }
    }
}
