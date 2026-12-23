using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChargeNanban.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddChargingSessions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "charging_sessions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    booking_id = table.Column<Guid>(type: "uuid", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    ended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    units_kwh = table.Column<decimal>(type: "numeric(8,3)", nullable: false, defaultValue: 0m),
                    unit_price_snapshot = table.Column<decimal>(type: "numeric(8,2)", nullable: false),
                    total_cost = table.Column<decimal>(type: "numeric(10,2)", nullable: false, defaultValue: 0m),
                    theoretical_max_kwh = table.Column<decimal>(type: "numeric(8,3)", nullable: false, defaultValue: 0m),
                    exceeds_theoretical_max = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    driver_confirmation_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "pending"),
                    dispute_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    driver_confirmed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    payment_mode = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, defaultValue: "MOCK"),
                    payment_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "pending"),
                    payment_reference = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    paid_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_charging_sessions", x => x.id);
                    table.CheckConstraint("ck_charging_sessions_confirmation", "driver_confirmation_status IN ('pending', 'confirmed', 'disputed')");
                    table.CheckConstraint("ck_charging_sessions_payment_mode", "payment_mode = 'MOCK'");
                    table.CheckConstraint("ck_charging_sessions_payment_status", "payment_status IN ('pending', 'paid_mock')");
                    table.CheckConstraint("ck_charging_sessions_time_order", "ended_at IS NULL OR ended_at >= started_at");
                    table.CheckConstraint("ck_charging_sessions_total_cost", "total_cost >= 0");
                    table.CheckConstraint("ck_charging_sessions_units", "units_kwh >= 0");
                    table.ForeignKey(
                        name: "FK_charging_sessions_bookings_booking_id",
                        column: x => x.booking_id,
                        principalTable: "bookings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_charging_sessions_booking_unique",
                table: "charging_sessions",
                column: "booking_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "charging_sessions");
        }
    }
}
