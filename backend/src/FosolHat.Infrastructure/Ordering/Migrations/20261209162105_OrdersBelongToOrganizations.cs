using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FosolHat.Infrastructure.Ordering.Migrations
{
    /// <inheritdoc />
    public partial class OrdersBelongToOrganizations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Until now orders belonged to a user, not an organization. Their user id can't become an organization id,
            // and there are no real orders yet (only development data), so the old orders are removed (lines cascade).
            migrationBuilder.Sql("DELETE FROM ordering.orders;");

            migrationBuilder.RenameColumn(
                name: "buyer_user_id",
                schema: "ordering",
                table: "orders",
                newName: "organization_id");

            migrationBuilder.RenameIndex(
                name: "ix_orders_cycle_id_buyer_user_id",
                schema: "ordering",
                table: "orders",
                newName: "ix_orders_cycle_id_organization_id");

            migrationBuilder.AddColumn<Guid>(
                name: "created_by_user_id",
                schema: "ordering",
                table: "orders",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<string>(
                name: "market",
                schema: "ordering",
                table: "orders",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "created_by_user_id",
                schema: "ordering",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "market",
                schema: "ordering",
                table: "orders");

            migrationBuilder.RenameColumn(
                name: "organization_id",
                schema: "ordering",
                table: "orders",
                newName: "buyer_user_id");

            migrationBuilder.RenameIndex(
                name: "ix_orders_cycle_id_organization_id",
                schema: "ordering",
                table: "orders",
                newName: "ix_orders_cycle_id_buyer_user_id");
        }
    }
}
