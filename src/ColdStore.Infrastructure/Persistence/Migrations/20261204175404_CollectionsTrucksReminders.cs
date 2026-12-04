using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ColdStore.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CollectionsTrucksReminders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "truck_load_id",
                table: "outward_gate_passes",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "collections",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    payer_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    payer_customer_id = table.Column<Guid>(type: "uuid", nullable: true),
                    amount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    received_on = table.Column<DateOnly>(type: "date", nullable: false),
                    method = table.Column<int>(type: "integer", nullable: false),
                    reference = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    status = table.Column<int>(type: "integer", nullable: false),
                    void_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    client_request_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_collections", x => x.id);
                    table.CheckConstraint("ck_collections_amount_positive", "amount > 0");
                    table.ForeignKey(
                        name: "fk_collections_customers_payer_customer_id",
                        column: x => x.payer_customer_id,
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_collections_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "payment_reminders",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    due_on = table.Column<DateOnly>(type: "date", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    source_number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    status = table.Column<int>(type: "integer", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    closed_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_payment_reminders", x => x.id);
                    table.CheckConstraint("ck_payment_reminders_amount_positive", "amount IS NULL OR amount > 0");
                    table.ForeignKey(
                        name: "fk_payment_reminders_customers_customer_id",
                        column: x => x.customer_id,
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_payment_reminders_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "truck_loads",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    dispatched_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    facility_id = table.Column<Guid>(type: "uuid", nullable: false),
                    vehicle_number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    collected_by = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    collector_cnic = table.Column<string>(type: "character varying(13)", maxLength: 13, nullable: true),
                    remarks = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    client_request_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_truck_loads", x => x.id);
                    table.ForeignKey(
                        name: "fk_truck_loads_facilities_facility_id",
                        column: x => x.facility_id,
                        principalTable: "facilities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_truck_loads_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "collection_shares",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    collection_id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    handling = table.Column<int>(type: "integer", nullable: false),
                    paid_out_how = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_collection_shares", x => x.id);
                    table.CheckConstraint("ck_collection_shares_amount_positive", "amount > 0");
                    table.ForeignKey(
                        name: "fk_collection_shares_collections_collection_id",
                        column: x => x.collection_id,
                        principalTable: "collections",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_collection_shares_customers_customer_id",
                        column: x => x.customer_id,
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_collection_shares_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_outward_gate_passes_truck_load_id",
                table: "outward_gate_passes",
                column: "truck_load_id");

            migrationBuilder.CreateIndex(
                name: "ix_collection_shares_collection_id_customer_id",
                table: "collection_shares",
                columns: new[] { "collection_id", "customer_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_collection_shares_customer_id",
                table: "collection_shares",
                column: "customer_id");

            migrationBuilder.CreateIndex(
                name: "ix_collection_shares_tenant_id",
                table: "collection_shares",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_collections_payer_customer_id",
                table: "collections",
                column: "payer_customer_id");

            migrationBuilder.CreateIndex(
                name: "ix_collections_tenant_id",
                table: "collections",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_collections_tenant_id_client_request_id",
                table: "collections",
                columns: new[] { "tenant_id", "client_request_id" },
                unique: true,
                filter: "client_request_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_collections_tenant_id_number",
                table: "collections",
                columns: new[] { "tenant_id", "number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_collections_tenant_id_received_on",
                table: "collections",
                columns: new[] { "tenant_id", "received_on" });

            migrationBuilder.CreateIndex(
                name: "ix_payment_reminders_customer_id",
                table: "payment_reminders",
                column: "customer_id");

            migrationBuilder.CreateIndex(
                name: "ix_payment_reminders_tenant_id",
                table: "payment_reminders",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_payment_reminders_tenant_id_status_due_on",
                table: "payment_reminders",
                columns: new[] { "tenant_id", "status", "due_on" });

            migrationBuilder.CreateIndex(
                name: "ix_truck_loads_facility_id",
                table: "truck_loads",
                column: "facility_id");

            migrationBuilder.CreateIndex(
                name: "ix_truck_loads_tenant_id",
                table: "truck_loads",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_truck_loads_tenant_id_client_request_id",
                table: "truck_loads",
                columns: new[] { "tenant_id", "client_request_id" },
                unique: true,
                filter: "client_request_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_truck_loads_tenant_id_dispatched_at",
                table: "truck_loads",
                columns: new[] { "tenant_id", "dispatched_at" });

            migrationBuilder.CreateIndex(
                name: "ix_truck_loads_tenant_id_number",
                table: "truck_loads",
                columns: new[] { "tenant_id", "number" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_outward_gate_passes_truck_loads_truck_load_id",
                table: "outward_gate_passes",
                column: "truck_load_id",
                principalTable: "truck_loads",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // Tenant-owned money and gate records: row-level security like every other tenant table.
            migrationBuilder.EnableTenantRls("collections");
            migrationBuilder.EnableTenantRls("collection_shares");
            migrationBuilder.EnableTenantRls("payment_reminders");
            migrationBuilder.EnableTenantRls("truck_loads");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DisableTenantRls("collections");
            migrationBuilder.DisableTenantRls("collection_shares");
            migrationBuilder.DisableTenantRls("payment_reminders");
            migrationBuilder.DisableTenantRls("truck_loads");
            migrationBuilder.DropForeignKey(
                name: "fk_outward_gate_passes_truck_loads_truck_load_id",
                table: "outward_gate_passes");

            migrationBuilder.DropTable(
                name: "collection_shares");

            migrationBuilder.DropTable(
                name: "payment_reminders");

            migrationBuilder.DropTable(
                name: "truck_loads");

            migrationBuilder.DropTable(
                name: "collections");

            migrationBuilder.DropIndex(
                name: "ix_outward_gate_passes_truck_load_id",
                table: "outward_gate_passes");

            migrationBuilder.DropColumn(
                name: "truck_load_id",
                table: "outward_gate_passes");
        }
    }
}
