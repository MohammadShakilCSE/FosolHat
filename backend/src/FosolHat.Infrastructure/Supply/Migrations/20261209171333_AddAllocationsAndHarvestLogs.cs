using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FosolHat.Infrastructure.Supply.Migrations
{
    /// <inheritdoc />
    public partial class AddAllocationsAndHarvestLogs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "allocations",
                schema: "supply",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    cycle_id = table.Column<Guid>(type: "uuid", nullable: false),
                    hub_id = table.Column<Guid>(type: "uuid", nullable: false),
                    farmer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_name_bn = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    product_name_en = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    unit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    quantity = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    farmer_price = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    grade_a_premium_percent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_allocations", x => x.id);
                    table.ForeignKey(
                        name: "fk_allocations_farmers_farmer_id",
                        column: x => x.farmer_id,
                        principalSchema: "supply",
                        principalTable: "farmers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_allocations_hubs_hub_id",
                        column: x => x.hub_id,
                        principalSchema: "supply",
                        principalTable: "hubs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "harvest_logs",
                schema: "supply",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    quantity = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    grade = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    replaces_harvest_log_id = table.Column<Guid>(type: "uuid", nullable: true),
                    note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    logged_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    logged_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    allocation_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_harvest_logs", x => x.id);
                    table.ForeignKey(
                        name: "fk_harvest_logs_allocations_allocation_id",
                        column: x => x.allocation_id,
                        principalSchema: "supply",
                        principalTable: "allocations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_allocations_cycle_id_farmer_id_product_id",
                schema: "supply",
                table: "allocations",
                columns: new[] { "cycle_id", "farmer_id", "product_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_allocations_cycle_id_hub_id",
                schema: "supply",
                table: "allocations",
                columns: new[] { "cycle_id", "hub_id" });

            migrationBuilder.CreateIndex(
                name: "ix_allocations_farmer_id",
                schema: "supply",
                table: "allocations",
                column: "farmer_id");

            migrationBuilder.CreateIndex(
                name: "ix_allocations_hub_id",
                schema: "supply",
                table: "allocations",
                column: "hub_id");

            migrationBuilder.CreateIndex(
                name: "ix_harvest_logs_allocation_id",
                schema: "supply",
                table: "harvest_logs",
                column: "allocation_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "harvest_logs",
                schema: "supply");

            migrationBuilder.DropTable(
                name: "allocations",
                schema: "supply");
        }
    }
}
