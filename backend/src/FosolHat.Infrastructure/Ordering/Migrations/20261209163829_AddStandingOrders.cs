using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FosolHat.Infrastructure.Ordering.Migrations
{
    /// <inheritdoc />
    public partial class AddStandingOrders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "from_standing_order",
                schema: "ordering",
                table: "orders",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "standing_orders",
                schema: "ordering",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_paused = table.Column<bool>(type: "boolean", nullable: false),
                    updated_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_standing_orders", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "standing_order_lines",
                schema: "ordering",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_name_bn = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    product_name_en = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    unit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    quantity = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    standing_order_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_standing_order_lines", x => x.id);
                    table.ForeignKey(
                        name: "fk_standing_order_lines_standing_orders_standing_order_id",
                        column: x => x.standing_order_id,
                        principalSchema: "ordering",
                        principalTable: "standing_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_standing_order_lines_standing_order_id_product_id",
                schema: "ordering",
                table: "standing_order_lines",
                columns: new[] { "standing_order_id", "product_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_standing_orders_organization_id",
                schema: "ordering",
                table: "standing_orders",
                column: "organization_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "standing_order_lines",
                schema: "ordering");

            migrationBuilder.DropTable(
                name: "standing_orders",
                schema: "ordering");

            migrationBuilder.DropColumn(
                name: "from_standing_order",
                schema: "ordering",
                table: "orders");
        }
    }
}
