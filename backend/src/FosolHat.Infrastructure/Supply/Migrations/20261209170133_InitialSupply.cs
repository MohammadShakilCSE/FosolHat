using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FosolHat.Infrastructure.Supply.Migrations
{
    /// <inheritdoc />
    public partial class InitialSupply : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "supply");

            migrationBuilder.CreateTable(
                name: "hubs",
                schema: "supply",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    area = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_hubs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "farmers",
                schema: "supply",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    hub_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    phone_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    village = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    bkash_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    registered_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_farmers", x => x.id);
                    table.ForeignKey(
                        name: "fk_farmers_hubs_hub_id",
                        column: x => x.hub_id,
                        principalSchema: "supply",
                        principalTable: "hubs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "hub_agents",
                schema: "supply",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    added_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    hub_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_hub_agents", x => x.id);
                    table.ForeignKey(
                        name: "fk_hub_agents_hubs_hub_id",
                        column: x => x.hub_id,
                        principalSchema: "supply",
                        principalTable: "hubs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_farmers_hub_id",
                schema: "supply",
                table: "farmers",
                column: "hub_id");

            migrationBuilder.CreateIndex(
                name: "ix_farmers_phone_number",
                schema: "supply",
                table: "farmers",
                column: "phone_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_hub_agents_hub_id",
                schema: "supply",
                table: "hub_agents",
                column: "hub_id");

            migrationBuilder.CreateIndex(
                name: "ix_hub_agents_user_id",
                schema: "supply",
                table: "hub_agents",
                column: "user_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_hubs_name",
                schema: "supply",
                table: "hubs",
                column: "name",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "farmers",
                schema: "supply");

            migrationBuilder.DropTable(
                name: "hub_agents",
                schema: "supply");

            migrationBuilder.DropTable(
                name: "hubs",
                schema: "supply");
        }
    }
}
