using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FosolHat.Infrastructure.Ordering.Migrations
{
    /// <inheritdoc />
    public partial class AddFarmBoxes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "farm_box_id",
                schema: "ordering",
                table: "orders",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "farm_boxes",
                schema: "ordering",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name_en = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    name_bn = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    description_en = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    description_bn = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    approx_price = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_farm_boxes", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "farm_box_subscriptions",
                schema: "ordering",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    farm_box_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_paused = table.Column<bool>(type: "boolean", nullable: false),
                    updated_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_farm_box_subscriptions", x => x.id);
                    table.ForeignKey(
                        name: "fk_farm_box_subscriptions_farm_boxes_farm_box_id",
                        column: x => x.farm_box_id,
                        principalSchema: "ordering",
                        principalTable: "farm_boxes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "farm_box_weeks",
                schema: "ordering",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    farm_box_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cycle_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_farm_box_weeks", x => x.id);
                    table.ForeignKey(
                        name: "fk_farm_box_weeks_farm_boxes_farm_box_id",
                        column: x => x.farm_box_id,
                        principalSchema: "ordering",
                        principalTable: "farm_boxes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "farm_box_items",
                schema: "ordering",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_name_bn = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    product_name_en = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    unit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    quantity = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    farm_box_week_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_farm_box_items", x => x.id);
                    table.ForeignKey(
                        name: "fk_farm_box_items_farm_box_weeks_farm_box_week_id",
                        column: x => x.farm_box_week_id,
                        principalSchema: "ordering",
                        principalTable: "farm_box_weeks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_farm_box_items_farm_box_week_id_product_id",
                schema: "ordering",
                table: "farm_box_items",
                columns: new[] { "farm_box_week_id", "product_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_farm_box_subscriptions_farm_box_id",
                schema: "ordering",
                table: "farm_box_subscriptions",
                column: "farm_box_id");

            migrationBuilder.CreateIndex(
                name: "ix_farm_box_subscriptions_organization_id",
                schema: "ordering",
                table: "farm_box_subscriptions",
                column: "organization_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_farm_box_weeks_cycle_id",
                schema: "ordering",
                table: "farm_box_weeks",
                column: "cycle_id");

            migrationBuilder.CreateIndex(
                name: "ix_farm_box_weeks_farm_box_id_cycle_id",
                schema: "ordering",
                table: "farm_box_weeks",
                columns: new[] { "farm_box_id", "cycle_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "farm_box_items",
                schema: "ordering");

            migrationBuilder.DropTable(
                name: "farm_box_subscriptions",
                schema: "ordering");

            migrationBuilder.DropTable(
                name: "farm_box_weeks",
                schema: "ordering");

            migrationBuilder.DropTable(
                name: "farm_boxes",
                schema: "ordering");

            migrationBuilder.DropColumn(
                name: "farm_box_id",
                schema: "ordering",
                table: "orders");
        }
    }
}
