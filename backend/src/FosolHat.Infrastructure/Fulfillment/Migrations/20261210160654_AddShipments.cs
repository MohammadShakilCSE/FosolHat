using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FosolHat.Infrastructure.Fulfillment.Migrations
{
    /// <inheritdoc />
    public partial class AddShipments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "shipment_id",
                schema: "fulfillment",
                table: "deliveries",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "shipments",
                schema: "fulfillment",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    cycle_id = table.Column<Guid>(type: "uuid", nullable: false),
                    hub_id = table.Column<Guid>(type: "uuid", nullable: false),
                    vehicle_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    truck_driver_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    truck_driver_phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    dispatched_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    arrived_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_shipments", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_deliveries_shipment_id",
                schema: "fulfillment",
                table: "deliveries",
                column: "shipment_id");

            migrationBuilder.CreateIndex(
                name: "ix_shipments_cycle_id_hub_id",
                schema: "fulfillment",
                table: "shipments",
                columns: new[] { "cycle_id", "hub_id" });

            migrationBuilder.AddForeignKey(
                name: "fk_deliveries_shipments_shipment_id",
                schema: "fulfillment",
                table: "deliveries",
                column: "shipment_id",
                principalSchema: "fulfillment",
                principalTable: "shipments",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_deliveries_shipments_shipment_id",
                schema: "fulfillment",
                table: "deliveries");

            migrationBuilder.DropTable(
                name: "shipments",
                schema: "fulfillment");

            migrationBuilder.DropIndex(
                name: "ix_deliveries_shipment_id",
                schema: "fulfillment",
                table: "deliveries");

            migrationBuilder.DropColumn(
                name: "shipment_id",
                schema: "fulfillment",
                table: "deliveries");
        }
    }
}
