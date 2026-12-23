using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NetTopologySuite.Geometries;

#nullable disable

namespace ChargeNanban.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddHostListings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "host_listings",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    owner_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    host_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    address_line = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    location = table.Column<Point>(type: "geography(Point, 4326)", nullable: false),
                    charger_kw = table.Column<decimal>(type: "numeric(6,2)", nullable: false),
                    plug_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    price_per_kwh = table.Column<decimal>(type: "numeric(8,2)", nullable: false),
                    is_24_hours = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    open_time = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    close_time = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    timezone = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, defaultValue: "Asia/Kolkata"),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    verification_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "pending"),
                    verified_by = table.Column<Guid>(type: "uuid", nullable: true),
                    verified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    rejection_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    avg_rating = table.Column<decimal>(type: "numeric(3,2)", nullable: false, defaultValue: 0m),
                    rating_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_host_listings", x => x.id);
                    table.CheckConstraint("ck_host_listings_charger_kw", "charger_kw > 0");
                    table.CheckConstraint("ck_host_listings_host_type", "host_type IN ('hotel', 'restaurant', 'market', 'home')");
                    table.CheckConstraint("ck_host_listings_hours", "is_24_hours = true OR (open_time IS NOT NULL AND close_time IS NOT NULL AND open_time <> close_time)");
                    table.CheckConstraint("ck_host_listings_plug_type", "plug_type IN ('type2', 'ccs2', 'bharat_ac001', 'bharat_dc001', 'gb_t', 'wall_15a')");
                    table.CheckConstraint("ck_host_listings_price_per_kwh", "price_per_kwh >= 0");
                    table.CheckConstraint("ck_host_listings_verification_status", "verification_status IN ('pending', 'verified', 'rejected')");
                    table.ForeignKey(
                        name: "FK_host_listings_users_owner_id",
                        column: x => x.owner_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_host_listings_users_verified_by",
                        column: x => x.verified_by,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "ix_host_listings_location_gist",
                table: "host_listings",
                column: "location")
                .Annotation("Npgsql:IndexMethod", "gist");

            migrationBuilder.CreateIndex(
                name: "ix_host_listings_owner_id",
                table: "host_listings",
                column: "owner_id");

            migrationBuilder.CreateIndex(
                name: "ix_host_listings_search_filters",
                table: "host_listings",
                columns: new[] { "verification_status", "is_active", "host_type", "plug_type" });

            migrationBuilder.CreateIndex(
                name: "IX_host_listings_verified_by",
                table: "host_listings",
                column: "verified_by");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "host_listings");
        }
    }
}
