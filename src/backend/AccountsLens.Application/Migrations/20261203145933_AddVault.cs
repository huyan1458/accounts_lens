using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AccountsLens.Application.Migrations
{
    /// <inheritdoc />
    public partial class AddVault : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "vault_accounts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    display_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    masked_login_name = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    has_password = table.Column<bool>(type: "boolean", nullable: false),
                    has_totp = table.Column<bool>(type: "boolean", nullable: false),
                    revision = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_vault_accounts", x => x.id);
                    table.ForeignKey(
                        name: "fk_vault_accounts_user_entity_owner_id",
                        column: x => x.owner_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "vault_credential_versions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    change = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    revision = table.Column<long>(type: "bigint", nullable: false),
                    key_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    payload = table.Column<byte[]>(type: "bytea", nullable: true),
                    changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    changed_by_user_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_vault_credential_versions", x => x.id);
                    table.CheckConstraint("ck_vault_credential_versions_payload", "(change = 'Removed' AND key_id IS NULL AND payload IS NULL) OR (change IN ('Added', 'Replaced') AND key_id IS NOT NULL AND payload IS NOT NULL)");
                    table.ForeignKey(
                        name: "fk_vault_credential_versions_vault_accounts_account_id",
                        column: x => x.account_id,
                        principalTable: "vault_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "vault_write_receipts",
                columns: table => new
                {
                    scope = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    key_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    fingerprint = table.Column<byte[]>(type: "bytea", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    revision = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_vault_write_receipts", x => x.scope);
                    table.ForeignKey(
                        name: "fk_vault_write_receipts_vault_accounts_account_id",
                        column: x => x.account_id,
                        principalTable: "vault_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_vault_accounts_owner_updated_id",
                table: "vault_accounts",
                columns: new[] { "owner_id", "updated_at", "id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "ix_vault_credential_versions_history",
                table: "vault_credential_versions",
                columns: new[] { "account_id", "revision", "id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "ux_vault_credential_versions_account_kind_revision",
                table: "vault_credential_versions",
                columns: new[] { "account_id", "kind", "revision" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_vault_write_receipts_account_id",
                table: "vault_write_receipts",
                column: "account_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "vault_credential_versions");

            migrationBuilder.DropTable(
                name: "vault_write_receipts");

            migrationBuilder.DropTable(
                name: "vault_accounts");
        }
    }
}
