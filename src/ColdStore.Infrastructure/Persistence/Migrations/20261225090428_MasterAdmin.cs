using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ColdStore.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MasterAdmin : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "deleted_at",
                table: "users",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_master_admin",
                table: "users",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "platform_rights",
                table: "users",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // Until now every portal admin had full access, so nobody loses any: they all start as master admins.
            // The new stamp signs them out once, so the web app picks up their rights at the next sign-in.
            migrationBuilder.Sql("UPDATE users SET is_master_admin = true, security_stamp = upper(replace(gen_random_uuid()::text, '-', '')) WHERE tenant_id IS NULL;");

            migrationBuilder.CreateTable(
                name: "platform_audit_entries",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    action = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    subject_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subject_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    subject_email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    actor_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    data = table.Column<string>(type: "jsonb", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_platform_audit_entries", x => x.id);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_users_platform_rights_no_tenant",
                table: "users",
                sql: "tenant_id IS NULL OR (NOT is_master_admin AND platform_rights = 0)");

            migrationBuilder.CreateIndex(
                name: "ix_platform_audit_entries_created_at",
                table: "platform_audit_entries",
                column: "created_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "platform_audit_entries");

            migrationBuilder.DropCheckConstraint(
                name: "ck_users_platform_rights_no_tenant",
                table: "users");

            migrationBuilder.DropColumn(
                name: "deleted_at",
                table: "users");

            migrationBuilder.DropColumn(
                name: "is_master_admin",
                table: "users");

            migrationBuilder.DropColumn(
                name: "platform_rights",
                table: "users");
        }
    }
}
