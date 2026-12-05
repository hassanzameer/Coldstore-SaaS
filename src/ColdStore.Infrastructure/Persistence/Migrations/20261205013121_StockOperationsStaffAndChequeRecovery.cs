using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ColdStore.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class StockOperationsStaffAndChequeRecovery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_lots_inward_gate_pass_id",
                table: "lots");

            migrationBuilder.AlterColumn<Guid>(
                name: "inward_gate_pass_id",
                table: "lots",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "owned_from",
                table: "lots",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ownership_transfer_id",
                table: "lots",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "parent_lot_id",
                table: "lots",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "season_rent_prepaid",
                table: "lots",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "void_recovery",
                table: "collections",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "voided_at",
                table: "collections",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "voided_by_user_id",
                table: "collections",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "chamber_moves",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    moved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    facility_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lot_id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_chamber_id = table.Column<Guid>(type: "uuid", nullable: false),
                    to_chamber_id = table.Column<Guid>(type: "uuid", nullable: false),
                    bags = table.Column<int>(type: "integer", nullable: false),
                    remarks = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    client_request_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_chamber_moves", x => x.id);
                    table.CheckConstraint("ck_chamber_moves_bags_positive", "bags > 0");
                    table.CheckConstraint("ck_chamber_moves_chambers_differ", "from_chamber_id <> to_chamber_id");
                    table.ForeignKey(
                        name: "fk_chamber_moves_chambers_from_chamber_id",
                        column: x => x.from_chamber_id,
                        principalTable: "chambers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_chamber_moves_chambers_to_chamber_id",
                        column: x => x.to_chamber_id,
                        principalTable: "chambers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_chamber_moves_facilities_facility_id",
                        column: x => x.facility_id,
                        principalTable: "facilities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_chamber_moves_lots_lot_id",
                        column: x => x.lot_id,
                        principalTable: "lots",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_chamber_moves_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ownership_transfers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    transferred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    facility_id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    to_customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rent_paid_by = table.Column<int>(type: "integer", nullable: false),
                    agreed_price = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    remarks = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("pk_ownership_transfers", x => x.id);
                    table.CheckConstraint("ck_ownership_transfers_parties_differ", "from_customer_id <> to_customer_id");
                    table.ForeignKey(
                        name: "fk_ownership_transfers_customers_from_customer_id",
                        column: x => x.from_customer_id,
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_ownership_transfers_customers_to_customer_id",
                        column: x => x.to_customer_id,
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_ownership_transfers_facilities_facility_id",
                        column: x => x.facility_id,
                        principalTable: "facilities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_ownership_transfers_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "stock_counts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    counted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    facility_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lot_id = table.Column<Guid>(type: "uuid", nullable: false),
                    chamber_id = table.Column<Guid>(type: "uuid", nullable: false),
                    book_bags = table.Column<int>(type: "integer", nullable: false),
                    counted_bags = table.Column<int>(type: "integer", nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stock_counts", x => x.id);
                    table.CheckConstraint("ck_stock_counts_counted_nonnegative", "counted_bags >= 0 AND counted_bags <> book_bags");
                    table.ForeignKey(
                        name: "fk_stock_counts_chambers_chamber_id",
                        column: x => x.chamber_id,
                        principalTable: "chambers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_stock_counts_facilities_facility_id",
                        column: x => x.facility_id,
                        principalTable: "facilities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_stock_counts_lots_lot_id",
                        column: x => x.lot_id,
                        principalTable: "lots",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_stock_counts_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ownership_transfer_lines",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    ownership_transfer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_lot_id = table.Column<Guid>(type: "uuid", nullable: false),
                    to_lot_id = table.Column<Guid>(type: "uuid", nullable: false),
                    chamber_id = table.Column<Guid>(type: "uuid", nullable: false),
                    bags = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ownership_transfer_lines", x => x.id);
                    table.CheckConstraint("ck_ownership_transfer_lines_bags_positive", "bags > 0");
                    table.ForeignKey(
                        name: "fk_ownership_transfer_lines_chambers_chamber_id",
                        column: x => x.chamber_id,
                        principalTable: "chambers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_ownership_transfer_lines_lots_from_lot_id",
                        column: x => x.from_lot_id,
                        principalTable: "lots",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_ownership_transfer_lines_lots_to_lot_id",
                        column: x => x.to_lot_id,
                        principalTable: "lots",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_ownership_transfer_lines_ownership_transfers_ownership_tran",
                        column: x => x.ownership_transfer_id,
                        principalTable: "ownership_transfers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_ownership_transfer_lines_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_lots_inward_gate_pass_id",
                table: "lots",
                column: "inward_gate_pass_id",
                unique: true,
                filter: "inward_gate_pass_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_lots_ownership_transfer_id",
                table: "lots",
                column: "ownership_transfer_id");

            migrationBuilder.CreateIndex(
                name: "ix_lots_parent_lot_id",
                table: "lots",
                column: "parent_lot_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_lots_one_source",
                table: "lots",
                sql: "(inward_gate_pass_id IS NULL) <> (ownership_transfer_id IS NULL)");

            migrationBuilder.CreateIndex(
                name: "ix_chamber_moves_facility_id",
                table: "chamber_moves",
                column: "facility_id");

            migrationBuilder.CreateIndex(
                name: "ix_chamber_moves_from_chamber_id",
                table: "chamber_moves",
                column: "from_chamber_id");

            migrationBuilder.CreateIndex(
                name: "ix_chamber_moves_lot_id",
                table: "chamber_moves",
                column: "lot_id");

            migrationBuilder.CreateIndex(
                name: "ix_chamber_moves_tenant_id",
                table: "chamber_moves",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_chamber_moves_tenant_id_client_request_id",
                table: "chamber_moves",
                columns: new[] { "tenant_id", "client_request_id" },
                unique: true,
                filter: "client_request_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_chamber_moves_tenant_id_number",
                table: "chamber_moves",
                columns: new[] { "tenant_id", "number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_chamber_moves_to_chamber_id",
                table: "chamber_moves",
                column: "to_chamber_id");

            migrationBuilder.CreateIndex(
                name: "ix_ownership_transfer_lines_chamber_id",
                table: "ownership_transfer_lines",
                column: "chamber_id");

            migrationBuilder.CreateIndex(
                name: "ix_ownership_transfer_lines_from_lot_id",
                table: "ownership_transfer_lines",
                column: "from_lot_id");

            migrationBuilder.CreateIndex(
                name: "ix_ownership_transfer_lines_ownership_transfer_id",
                table: "ownership_transfer_lines",
                column: "ownership_transfer_id");

            migrationBuilder.CreateIndex(
                name: "ix_ownership_transfer_lines_tenant_id",
                table: "ownership_transfer_lines",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_ownership_transfer_lines_to_lot_id",
                table: "ownership_transfer_lines",
                column: "to_lot_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_ownership_transfers_facility_id",
                table: "ownership_transfers",
                column: "facility_id");

            migrationBuilder.CreateIndex(
                name: "ix_ownership_transfers_from_customer_id",
                table: "ownership_transfers",
                column: "from_customer_id");

            migrationBuilder.CreateIndex(
                name: "ix_ownership_transfers_tenant_id",
                table: "ownership_transfers",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_ownership_transfers_tenant_id_client_request_id",
                table: "ownership_transfers",
                columns: new[] { "tenant_id", "client_request_id" },
                unique: true,
                filter: "client_request_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_ownership_transfers_tenant_id_number",
                table: "ownership_transfers",
                columns: new[] { "tenant_id", "number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_ownership_transfers_tenant_id_transferred_at",
                table: "ownership_transfers",
                columns: new[] { "tenant_id", "transferred_at" });

            migrationBuilder.CreateIndex(
                name: "ix_ownership_transfers_to_customer_id",
                table: "ownership_transfers",
                column: "to_customer_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_counts_chamber_id",
                table: "stock_counts",
                column: "chamber_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_counts_facility_id",
                table: "stock_counts",
                column: "facility_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_counts_lot_id",
                table: "stock_counts",
                column: "lot_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_counts_tenant_id",
                table: "stock_counts",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_counts_tenant_id_number",
                table: "stock_counts",
                columns: new[] { "tenant_id", "number" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_lots_lots_parent_lot_id",
                table: "lots",
                column: "parent_lot_id",
                principalTable: "lots",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_lots_ownership_transfers_ownership_transfer_id",
                table: "lots",
                column: "ownership_transfer_id",
                principalTable: "ownership_transfers",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // Tenant isolation in the database itself, as for every other tenant-owned table (ADR 0003).
            migrationBuilder.EnableTenantRls("ownership_transfers");
            migrationBuilder.EnableTenantRls("ownership_transfer_lines");
            migrationBuilder.EnableTenantRls("chamber_moves");
            migrationBuilder.EnableTenantRls("stock_counts");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DisableTenantRls("ownership_transfers");
            migrationBuilder.DisableTenantRls("ownership_transfer_lines");
            migrationBuilder.DisableTenantRls("chamber_moves");
            migrationBuilder.DisableTenantRls("stock_counts");

            migrationBuilder.DropForeignKey(
                name: "fk_lots_lots_parent_lot_id",
                table: "lots");

            migrationBuilder.DropForeignKey(
                name: "fk_lots_ownership_transfers_ownership_transfer_id",
                table: "lots");

            migrationBuilder.DropTable(
                name: "chamber_moves");

            migrationBuilder.DropTable(
                name: "ownership_transfer_lines");

            migrationBuilder.DropTable(
                name: "stock_counts");

            migrationBuilder.DropTable(
                name: "ownership_transfers");

            migrationBuilder.DropIndex(
                name: "ix_lots_inward_gate_pass_id",
                table: "lots");

            migrationBuilder.DropIndex(
                name: "ix_lots_ownership_transfer_id",
                table: "lots");

            migrationBuilder.DropIndex(
                name: "ix_lots_parent_lot_id",
                table: "lots");

            migrationBuilder.DropCheckConstraint(
                name: "ck_lots_one_source",
                table: "lots");

            migrationBuilder.DropColumn(
                name: "owned_from",
                table: "lots");

            migrationBuilder.DropColumn(
                name: "ownership_transfer_id",
                table: "lots");

            migrationBuilder.DropColumn(
                name: "parent_lot_id",
                table: "lots");

            migrationBuilder.DropColumn(
                name: "season_rent_prepaid",
                table: "lots");

            migrationBuilder.DropColumn(
                name: "void_recovery",
                table: "collections");

            migrationBuilder.DropColumn(
                name: "voided_at",
                table: "collections");

            migrationBuilder.DropColumn(
                name: "voided_by_user_id",
                table: "collections");

            migrationBuilder.AlterColumn<Guid>(
                name: "inward_gate_pass_id",
                table: "lots",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_lots_inward_gate_pass_id",
                table: "lots",
                column: "inward_gate_pass_id",
                unique: true);
        }
    }
}
