using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AccountsLens.Application.Migrations
{
    /// <inheritdoc />
    public partial class AddProfileLoginHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "login_method",
                table: "security_events",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "source_network",
                table: "security_events",
                type: "character varying(42)",
                maxLength: 42,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_security_events_user_type_result_recent",
                table: "security_events",
                columns: new[] { "actor_user_id", "event_type", "result", "occurred_at", "id" },
                descending: new[] { false, false, false, true, true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_security_events_user_type_result_recent",
                table: "security_events");

            migrationBuilder.DropColumn(
                name: "login_method",
                table: "security_events");

            migrationBuilder.DropColumn(
                name: "source_network",
                table: "security_events");
        }
    }
}
