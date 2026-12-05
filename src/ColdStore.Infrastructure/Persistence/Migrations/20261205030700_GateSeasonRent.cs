using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ColdStore.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class GateSeasonRent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "season_rent_at_issue",
                table: "ownership_transfers",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "season_rent_at_issue",
                table: "outward_gate_passes",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: false,
                defaultValue: 0m);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "season_rent_at_issue",
                table: "ownership_transfers");

            migrationBuilder.DropColumn(
                name: "season_rent_at_issue",
                table: "outward_gate_passes");
        }
    }
}
