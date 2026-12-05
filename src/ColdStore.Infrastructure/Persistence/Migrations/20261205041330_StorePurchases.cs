using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ColdStore.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class StorePurchases : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "cash_paid_out",
                table: "ownership_transfers",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "is_store_purchase",
                table: "ownership_transfers",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "is_store_account",
                table: "customers",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "ix_customers_tenant_id_is_store_account",
                table: "customers",
                columns: new[] { "tenant_id", "is_store_account" },
                unique: true,
                filter: "is_store_account");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_customers_tenant_id_is_store_account",
                table: "customers");

            migrationBuilder.DropColumn(
                name: "cash_paid_out",
                table: "ownership_transfers");

            migrationBuilder.DropColumn(
                name: "is_store_purchase",
                table: "ownership_transfers");

            migrationBuilder.DropColumn(
                name: "is_store_account",
                table: "customers");
        }
    }
}
