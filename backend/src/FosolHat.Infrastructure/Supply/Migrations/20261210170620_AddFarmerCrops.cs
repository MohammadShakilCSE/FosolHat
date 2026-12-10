using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FosolHat.Infrastructure.Supply.Migrations
{
    /// <inheritdoc />
    public partial class AddFarmerCrops : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "farmer_crops",
                schema: "supply",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_name_bn = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    product_name_en = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    unit = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    weekly_quantity = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: true),
                    added_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    farmer_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_farmer_crops", x => x.id);
                    table.ForeignKey(
                        name: "fk_farmer_crops_farmers_farmer_id",
                        column: x => x.farmer_id,
                        principalSchema: "supply",
                        principalTable: "farmers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_farmer_crops_farmer_id_product_id",
                schema: "supply",
                table: "farmer_crops",
                columns: new[] { "farmer_id", "product_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_farmer_crops_product_id",
                schema: "supply",
                table: "farmer_crops",
                column: "product_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "farmer_crops",
                schema: "supply");
        }
    }
}
