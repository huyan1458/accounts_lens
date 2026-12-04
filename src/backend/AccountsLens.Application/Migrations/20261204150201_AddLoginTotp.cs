using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AccountsLens.Application.Migrations
{
    /// <inheritdoc />
    public partial class AddLoginTotp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "login_totp_binding_id",
                table: "users",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "login_totp_ciphertext",
                table: "users",
                type: "bytea",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "login_totp_last_step",
                table: "users",
                type: "bigint",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "login_totp_binding_id",
                table: "users");

            migrationBuilder.DropColumn(
                name: "login_totp_ciphertext",
                table: "users");

            migrationBuilder.DropColumn(
                name: "login_totp_last_step",
                table: "users");
        }
    }
}
