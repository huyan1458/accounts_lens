using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AccountsLens.Application.Migrations
{
    /// <inheritdoc />
    public partial class AddSshKeyEntries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "ssh_public_key_payload",
                table: "vault_credential_versions",
                type: "bytea",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "provider",
                table: "vault_accounts",
                type: "character varying(48)",
                maxLength: 48,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(48)",
                oldMaxLength: 48);

            migrationBuilder.AlterColumn<string>(
                name: "masked_login_name",
                table: "vault_accounts",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(16)",
                oldMaxLength: 16);

            migrationBuilder.AddColumn<string>(
                name: "kind",
                table: "vault_accounts",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Website");

            migrationBuilder.AddColumn<string>(
                name: "ssh_fingerprint",
                table: "vault_accounts",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_vault_credential_versions_ssh_public_key",
                table: "vault_credential_versions",
                sql: "(kind = 'SshKeyPair' AND ssh_public_key_payload IS NOT NULL AND change <> 'Removed') OR (kind <> 'SshKeyPair' AND ssh_public_key_payload IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_vault_accounts_kind_fields",
                table: "vault_accounts",
                sql: "(kind = 'Website' AND provider IS NOT NULL AND masked_login_name IS NOT NULL AND ssh_fingerprint IS NULL) OR (kind = 'SshKey' AND provider IS NULL AND masked_login_name IS NULL AND ssh_fingerprint IS NOT NULL AND NOT has_password AND NOT has_totp)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM vault_accounts WHERE kind = 'SshKey') THEN
                        RAISE EXCEPTION 'Cannot roll back AddSshKeyEntries while SSH key entries exist.';
                    END IF;
                END;
                $$;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "ck_vault_credential_versions_ssh_public_key",
                table: "vault_credential_versions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_vault_accounts_kind_fields",
                table: "vault_accounts");

            migrationBuilder.DropColumn(
                name: "ssh_public_key_payload",
                table: "vault_credential_versions");

            migrationBuilder.DropColumn(
                name: "kind",
                table: "vault_accounts");

            migrationBuilder.DropColumn(
                name: "ssh_fingerprint",
                table: "vault_accounts");

            migrationBuilder.AlterColumn<string>(
                name: "provider",
                table: "vault_accounts",
                type: "character varying(48)",
                maxLength: 48,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(48)",
                oldMaxLength: 48,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "masked_login_name",
                table: "vault_accounts",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(16)",
                oldMaxLength: 16,
                oldNullable: true);
        }
    }
}
