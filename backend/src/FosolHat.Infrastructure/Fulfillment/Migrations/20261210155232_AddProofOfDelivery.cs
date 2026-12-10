using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FosolHat.Infrastructure.Fulfillment.Migrations
{
    /// <inheritdoc />
    public partial class AddProofOfDelivery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "delivered_latitude",
                schema: "fulfillment",
                table: "deliveries",
                type: "numeric(9,6)",
                precision: 9,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "delivered_longitude",
                schema: "fulfillment",
                table: "deliveries",
                type: "numeric(9,6)",
                precision: 9,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "proof_photo_file_name",
                schema: "fulfillment",
                table: "deliveries",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "delivered_latitude",
                schema: "fulfillment",
                table: "deliveries");

            migrationBuilder.DropColumn(
                name: "delivered_longitude",
                schema: "fulfillment",
                table: "deliveries");

            migrationBuilder.DropColumn(
                name: "proof_photo_file_name",
                schema: "fulfillment",
                table: "deliveries");
        }
    }
}
