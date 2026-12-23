using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChargeNanban.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBookings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "bookings",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    driver_id = table.Column<Guid>(type: "uuid", nullable: false),
                    host_listing_id = table.Column<Guid>(type: "uuid", nullable: false),
                    start_time = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    end_time = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "confirmed"),
                    price_per_kwh_snapshot = table.Column<decimal>(type: "numeric(8,2)", nullable: false),
                    estimated_kwh = table.Column<decimal>(type: "numeric(8,2)", nullable: false),
                    estimated_cost = table.Column<decimal>(type: "numeric(10,2)", nullable: false),
                    otp_hash = table.Column<string>(type: "text", nullable: true),
                    otp_expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    otp_attempts = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0),
                    otp_verified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_bookings", x => x.id);
                    table.CheckConstraint("ck_bookings_estimated_cost", "estimated_cost >= 0");
                    table.CheckConstraint("ck_bookings_estimated_kwh", "estimated_kwh >= 0");
                    table.CheckConstraint("ck_bookings_price_snapshot", "price_per_kwh_snapshot >= 0");
                    table.CheckConstraint("ck_bookings_status", "status IN ('confirmed', 'active', 'completed', 'cancelled', 'expired')");
                    table.CheckConstraint("ck_bookings_time_order", "end_time > start_time");
                    table.ForeignKey(
                        name: "FK_bookings_host_listings_host_listing_id",
                        column: x => x.host_listing_id,
                        principalTable: "host_listings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_bookings_users_driver_id",
                        column: x => x.driver_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_bookings_driver_start",
                table: "bookings",
                columns: new[] { "driver_id", "start_time" });

            migrationBuilder.CreateIndex(
                name: "ix_bookings_host_start",
                table: "bookings",
                columns: new[] { "host_listing_id", "start_time" });

            // Database-level overlap prevention (requires btree_gist extension enabled in InitialAuthSchema).
            // Half-open range '[)' allows back-to-back bookings like 10:00-11:00 and 11:00-12:00.
            // Partial WHERE clause ensures cancelled and expired bookings free up the slot.
            migrationBuilder.Sql("""
                ALTER TABLE bookings
                ADD CONSTRAINT no_overlapping_bookings
                EXCLUDE USING gist (
                    host_listing_id WITH =,
                    tstzrange(start_time, end_time, '[)') WITH &&
                )
                WHERE (status IN ('confirmed', 'active'));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE bookings
                DROP CONSTRAINT IF EXISTS no_overlapping_bookings;
                """);

            migrationBuilder.DropTable(
                name: "bookings");
        }
    }
}
