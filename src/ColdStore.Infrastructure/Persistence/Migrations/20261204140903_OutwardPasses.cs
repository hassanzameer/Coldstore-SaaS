using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ColdStore.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OutwardPasses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "cancel_reason",
                table: "inward_gate_passes",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "cancelled_at",
                table: "inward_gate_passes",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "cancelled_by_user_id",
                table: "inward_gate_passes",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "audit_entries",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    action = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    entity_type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    entity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    data = table.Column<string>(type: "jsonb", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_entries", x => x.id);
                    table.ForeignKey(
                        name: "fk_audit_entries_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "stock_reservations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    lot_id = table.Column<Guid>(type: "uuid", nullable: false),
                    chamber_id = table.Column<Guid>(type: "uuid", nullable: false),
                    bags = table.Column<int>(type: "integer", nullable: false),
                    held_for = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<int>(type: "integer", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stock_reservations", x => x.id);
                    table.CheckConstraint("ck_stock_reservations_bags_positive", "bags > 0");
                    table.ForeignKey(
                        name: "fk_stock_reservations_chambers_chamber_id",
                        column: x => x.chamber_id,
                        principalTable: "chambers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_stock_reservations_lots_lot_id",
                        column: x => x.lot_id,
                        principalTable: "lots",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_stock_reservations_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "outward_gate_passes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    dispatched_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    facility_id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    collected_by = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    collector_cnic = table.Column<string>(type: "character varying(13)", maxLength: 13, nullable: true),
                    vehicle_number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    remarks = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    reservation_id = table.Column<Guid>(type: "uuid", nullable: true),
                    dues_at_issue = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    dues_overridden = table.Column<bool>(type: "boolean", nullable: false),
                    dues_override_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    status = table.Column<int>(type: "integer", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    client_request_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    cancelled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    cancelled_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    cancel_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_outward_gate_passes", x => x.id);
                    table.ForeignKey(
                        name: "fk_outward_gate_passes_customers_customer_id",
                        column: x => x.customer_id,
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_outward_gate_passes_facilities_facility_id",
                        column: x => x.facility_id,
                        principalTable: "facilities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_outward_gate_passes_stock_reservations_reservation_id",
                        column: x => x.reservation_id,
                        principalTable: "stock_reservations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_outward_gate_passes_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "outward_gate_pass_lines",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    outward_gate_pass_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lot_id = table.Column<Guid>(type: "uuid", nullable: false),
                    chamber_id = table.Column<Guid>(type: "uuid", nullable: false),
                    bags = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_outward_gate_pass_lines", x => x.id);
                    table.CheckConstraint("ck_outward_lines_bags_positive", "bags > 0");
                    table.ForeignKey(
                        name: "fk_outward_gate_pass_lines_chambers_chamber_id",
                        column: x => x.chamber_id,
                        principalTable: "chambers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_outward_gate_pass_lines_lots_lot_id",
                        column: x => x.lot_id,
                        principalTable: "lots",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_outward_gate_pass_lines_outward_gate_passes_outward_gate_pa",
                        column: x => x.outward_gate_pass_id,
                        principalTable: "outward_gate_passes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_outward_gate_pass_lines_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_audit_entries_tenant_id",
                table: "audit_entries",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_audit_entries_tenant_id_created_at",
                table: "audit_entries",
                columns: new[] { "tenant_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_audit_entries_tenant_id_entity_type_entity_id",
                table: "audit_entries",
                columns: new[] { "tenant_id", "entity_type", "entity_id" });

            migrationBuilder.CreateIndex(
                name: "ix_outward_gate_pass_lines_chamber_id",
                table: "outward_gate_pass_lines",
                column: "chamber_id");

            migrationBuilder.CreateIndex(
                name: "ix_outward_gate_pass_lines_lot_id",
                table: "outward_gate_pass_lines",
                column: "lot_id");

            migrationBuilder.CreateIndex(
                name: "ix_outward_gate_pass_lines_outward_gate_pass_id",
                table: "outward_gate_pass_lines",
                column: "outward_gate_pass_id");

            migrationBuilder.CreateIndex(
                name: "ix_outward_gate_pass_lines_tenant_id",
                table: "outward_gate_pass_lines",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_outward_gate_passes_customer_id",
                table: "outward_gate_passes",
                column: "customer_id");

            migrationBuilder.CreateIndex(
                name: "ix_outward_gate_passes_facility_id",
                table: "outward_gate_passes",
                column: "facility_id");

            migrationBuilder.CreateIndex(
                name: "ix_outward_gate_passes_reservation_id",
                table: "outward_gate_passes",
                column: "reservation_id");

            migrationBuilder.CreateIndex(
                name: "ix_outward_gate_passes_tenant_id",
                table: "outward_gate_passes",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_outward_gate_passes_tenant_id_client_request_id",
                table: "outward_gate_passes",
                columns: new[] { "tenant_id", "client_request_id" },
                unique: true,
                filter: "client_request_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_outward_gate_passes_tenant_id_dispatched_at",
                table: "outward_gate_passes",
                columns: new[] { "tenant_id", "dispatched_at" });

            migrationBuilder.CreateIndex(
                name: "ix_outward_gate_passes_tenant_id_number",
                table: "outward_gate_passes",
                columns: new[] { "tenant_id", "number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_stock_reservations_chamber_id",
                table: "stock_reservations",
                column: "chamber_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_reservations_lot_id",
                table: "stock_reservations",
                column: "lot_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_reservations_tenant_id",
                table: "stock_reservations",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_reservations_tenant_id_lot_id_status",
                table: "stock_reservations",
                columns: new[] { "tenant_id", "lot_id", "status" });

            foreach (var table in new[] { "audit_entries", "stock_reservations", "outward_gate_passes", "outward_gate_pass_lines" })
                migrationBuilder.EnableTenantRls(table);

            // The audit trail is append-only for the application role, like the stock ledger.
            migrationBuilder.Sql("""
                CREATE FUNCTION forbid_audit_entry_change() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN RAISE EXCEPTION 'audit_entries is append-only'; END $$;
                CREATE TRIGGER audit_entries_append_only BEFORE UPDATE OR DELETE ON audit_entries
                FOR EACH ROW EXECUTE FUNCTION forbid_audit_entry_change();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS audit_entries_append_only ON audit_entries; DROP FUNCTION IF EXISTS forbid_audit_entry_change();");
            foreach (var table in new[] { "audit_entries", "stock_reservations", "outward_gate_passes", "outward_gate_pass_lines" })
                migrationBuilder.DisableTenantRls(table);
            migrationBuilder.DropTable(
                name: "audit_entries");

            migrationBuilder.DropTable(
                name: "outward_gate_pass_lines");

            migrationBuilder.DropTable(
                name: "outward_gate_passes");

            migrationBuilder.DropTable(
                name: "stock_reservations");

            migrationBuilder.DropColumn(
                name: "cancel_reason",
                table: "inward_gate_passes");

            migrationBuilder.DropColumn(
                name: "cancelled_at",
                table: "inward_gate_passes");

            migrationBuilder.DropColumn(
                name: "cancelled_by_user_id",
                table: "inward_gate_passes");
        }
    }
}
