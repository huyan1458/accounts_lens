using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AccountsLens.Application.Migrations
{
    /// <inheritdoc />
    public partial class RemoveVaultKeyIds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_vault_credential_versions_payload",
                table: "vault_credential_versions");

            migrationBuilder.DropColumn(
                name: "key_id",
                table: "vault_write_receipts");

            migrationBuilder.DropColumn(
                name: "key_id",
                table: "vault_credential_versions");

            migrationBuilder.AddCheckConstraint(
                name: "ck_vault_credential_versions_payload",
                table: "vault_credential_versions",
                sql: "(change = 'Removed' AND payload IS NULL) OR (change IN ('Added', 'Replaced') AND payload IS NOT NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_vault_credential_versions_payload",
                table: "vault_credential_versions");

            migrationBuilder.AddColumn<string>(
                name: "key_id",
                table: "vault_write_receipts",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "single");

            migrationBuilder.AddColumn<string>(
                name: "key_id",
                table: "vault_credential_versions",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            // Restore the previous single-key release's marker for encrypted records.
            migrationBuilder.Sql("""
                UPDATE vault_credential_versions SET key_id = 'single' WHERE payload IS NOT NULL;
                ALTER TABLE vault_write_receipts ALTER COLUMN key_id DROP DEFAULT;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "ck_vault_credential_versions_payload",
                table: "vault_credential_versions",
                sql: "(change = 'Removed' AND key_id IS NULL AND payload IS NULL) OR (change IN ('Added', 'Replaced') AND key_id IS NOT NULL AND payload IS NOT NULL)");
        }
    }
}
