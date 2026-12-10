using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FosolHat.Infrastructure.Fulfillment.Migrations
{
    /// <inheritdoc />
    public partial class AddDeliverySlot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "delivery_slot",
                schema: "fulfillment",
                table: "deliveries",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                // Rows from before delivery slots: Morning (an empty string isn't a valid slot).
                defaultValue: "Morning");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "delivery_slot",
                schema: "fulfillment",
                table: "deliveries");
        }
    }
}
