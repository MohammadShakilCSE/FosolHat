using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FosolHat.Infrastructure.Cycles.Migrations
{
    /// <inheritdoc />
    public partial class InitialCycles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "cycles");

            migrationBuilder.CreateTable(
                name: "cycle_schedules",
                schema: "cycles",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    open_day = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    open_time = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    cutoff_day = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    cutoff_time = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    harvest_day = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    delivery_day = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cycle_schedules", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "cycles",
                schema: "cycles",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    schedule_id = table.Column<Guid>(type: "uuid", nullable: false),
                    open_date = table.Column<DateOnly>(type: "date", nullable: false),
                    opens_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    cutoff_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    harvest_date = table.Column<DateOnly>(type: "date", nullable: false),
                    delivery_date = table.Column<DateOnly>(type: "date", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    status_changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cycles", x => x.id);
                    table.ForeignKey(
                        name: "fk_cycles_cycle_schedules_schedule_id",
                        column: x => x.schedule_id,
                        principalSchema: "cycles",
                        principalTable: "cycle_schedules",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_cycle_schedules_name",
                schema: "cycles",
                table: "cycle_schedules",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_cycles_schedule_id_open_date",
                schema: "cycles",
                table: "cycles",
                columns: new[] { "schedule_id", "open_date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_cycles_status_cutoff_at",
                schema: "cycles",
                table: "cycles",
                columns: new[] { "status", "cutoff_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "cycles",
                schema: "cycles");

            migrationBuilder.DropTable(
                name: "cycle_schedules",
                schema: "cycles");
        }
    }
}
