using ChargeNanban.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace ChargeNanban.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<HostListing> HostListings => Set<HostListing>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<ChargingSession> ChargingSessions => Set<ChargingSession>();
    public DbSet<Rating> Ratings => Set<Rating>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasPostgresExtension("postgis");
        modelBuilder.HasPostgresExtension("btree_gist");
        modelBuilder.HasPostgresExtension("pgcrypto");

        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("users", table =>
            {
                table.HasCheckConstraint(
                    "ck_users_role",
                    "role IN ('driver', 'host', 'admin')");
            });

            entity.HasKey(u => u.Id);

            entity.Property(u => u.Id)
                .HasColumnName("id")
                .HasDefaultValueSql("gen_random_uuid()");

            entity.Property(u => u.FullName)
                .HasColumnName("full_name")
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(u => u.Email)
                .HasColumnName("email")
                .IsRequired()
                .HasMaxLength(254);

            entity.Property(u => u.PasswordHash)
                .HasColumnName("password_hash")
                .IsRequired();

            entity.Property(u => u.Role)
                .HasColumnName("role")
                .IsRequired()
                .HasMaxLength(20);

            entity.Property(u => u.CreatedAt)
                .HasColumnName("created_at")
                .HasDefaultValueSql("now()")
                .IsRequired();

            entity.Property(u => u.UpdatedAt)
                .HasColumnName("updated_at")
                .HasDefaultValueSql("now()")
                .IsRequired();

            // Email is normalized to lowercase in app code; unique index guarantees no duplicates.
            entity.HasIndex(u => u.Email)
                .IsUnique()
                .HasDatabaseName("ix_users_email_unique");
        });

        modelBuilder.Entity<HostListing>(entity =>
        {
            entity.ToTable("host_listings", table =>
            {
                table.HasCheckConstraint(
                    "ck_host_listings_host_type",
                    "host_type IN ('hotel', 'restaurant', 'market', 'home')");
                table.HasCheckConstraint(
                    "ck_host_listings_plug_type",
                    "plug_type IN ('type2', 'ccs2', 'bharat_ac001', 'bharat_dc001', 'gb_t', 'wall_15a')");
                table.HasCheckConstraint(
                    "ck_host_listings_verification_status",
                    "verification_status IN ('pending', 'verified', 'rejected')");
                table.HasCheckConstraint(
                    "ck_host_listings_charger_kw",
                    "charger_kw > 0");
                table.HasCheckConstraint(
                    "ck_host_listings_price_per_kwh",
                    "price_per_kwh >= 0");
                table.HasCheckConstraint(
                    "ck_host_listings_hours",
                    "is_24_hours = true OR (open_time IS NOT NULL AND close_time IS NOT NULL AND open_time <> close_time)");
            });

            entity.HasKey(h => h.Id);

            entity.Property(h => h.Id)
                .HasColumnName("id")
                .HasDefaultValueSql("gen_random_uuid()");

            entity.Property(h => h.OwnerId)
                .HasColumnName("owner_id")
                .IsRequired();

            entity.Property(h => h.Title)
                .HasColumnName("title")
                .IsRequired()
                .HasMaxLength(120);

            entity.Property(h => h.HostType)
                .HasColumnName("host_type")
                .IsRequired()
                .HasMaxLength(30);

            entity.Property(h => h.Description)
                .HasColumnName("description")
                .HasMaxLength(1000);

            entity.Property(h => h.AddressLine)
                .HasColumnName("address_line")
                .IsRequired()
                .HasMaxLength(300);

            entity.Property(h => h.City)
                .HasColumnName("city")
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(h => h.Location)
                .HasColumnName("location")
                .HasColumnType("geography(Point, 4326)")
                .IsRequired();

            entity.Property(h => h.ChargerKw)
                .HasColumnName("charger_kw")
                .HasColumnType("numeric(6,2)")
                .IsRequired();

            entity.Property(h => h.PlugType)
                .HasColumnName("plug_type")
                .IsRequired()
                .HasMaxLength(30);

            entity.Property(h => h.PricePerKwh)
                .HasColumnName("price_per_kwh")
                .HasColumnType("numeric(8,2)")
                .IsRequired();

            entity.Property(h => h.Is24Hours)
                .HasColumnName("is_24_hours")
                .HasDefaultValue(false)
                .IsRequired();

            entity.Property(h => h.OpenTime)
                .HasColumnName("open_time");

            entity.Property(h => h.CloseTime)
                .HasColumnName("close_time");

            entity.Property(h => h.Timezone)
                .HasColumnName("timezone")
                .HasDefaultValue("Asia/Kolkata")
                .IsRequired()
                .HasMaxLength(64);

            entity.Property(h => h.IsActive)
                .HasColumnName("is_active")
                .HasDefaultValue(true)
                .IsRequired();

            entity.Property(h => h.VerificationStatus)
                .HasColumnName("verification_status")
                .HasDefaultValue(VerificationStatuses.Pending)
                .IsRequired()
                .HasMaxLength(20);

            entity.Property(h => h.VerifiedBy)
                .HasColumnName("verified_by");

            entity.Property(h => h.VerifiedAt)
                .HasColumnName("verified_at");

            entity.Property(h => h.RejectionReason)
                .HasColumnName("rejection_reason")
                .HasMaxLength(500);

            entity.Property(h => h.AvgRating)
                .HasColumnName("avg_rating")
                .HasColumnType("numeric(3,2)")
                .HasDefaultValue(0m)
                .IsRequired();

            entity.Property(h => h.RatingCount)
                .HasColumnName("rating_count")
                .HasDefaultValue(0)
                .IsRequired();

            entity.Property(h => h.CreatedAt)
                .HasColumnName("created_at")
                .HasDefaultValueSql("now()")
                .IsRequired();

            entity.Property(h => h.UpdatedAt)
                .HasColumnName("updated_at")
                .HasDefaultValueSql("now()")
                .IsRequired();

            entity.HasOne(h => h.Owner)
                .WithMany()
                .HasForeignKey(h => h.OwnerId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(h => h.VerifiedByUser)
                .WithMany()
                .HasForeignKey(h => h.VerifiedBy)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(h => h.Location)
                .HasMethod("gist")
                .HasDatabaseName("ix_host_listings_location_gist");

            entity.HasIndex(h => new { h.VerificationStatus, h.IsActive, h.HostType, h.PlugType })
                .HasDatabaseName("ix_host_listings_search_filters");

            entity.HasIndex(h => h.OwnerId)
                .HasDatabaseName("ix_host_listings_owner_id");
        });

        modelBuilder.Entity<Booking>(entity =>
        {
            entity.ToTable("bookings", table =>
            {
                table.HasCheckConstraint(
                    "ck_bookings_time_order",
                    "end_time > start_time");
                table.HasCheckConstraint(
                    "ck_bookings_status",
                    "status IN ('confirmed', 'active', 'completed', 'cancelled', 'expired')");
                table.HasCheckConstraint(
                    "ck_bookings_price_snapshot",
                    "price_per_kwh_snapshot >= 0");
                table.HasCheckConstraint(
                    "ck_bookings_estimated_kwh",
                    "estimated_kwh >= 0");
                table.HasCheckConstraint(
                    "ck_bookings_estimated_cost",
                    "estimated_cost >= 0");
            });

            entity.HasKey(b => b.Id);

            entity.Property(b => b.Id)
                .HasColumnName("id")
                .HasDefaultValueSql("gen_random_uuid()");

            entity.Property(b => b.DriverId)
                .HasColumnName("driver_id")
                .IsRequired();

            entity.Property(b => b.HostListingId)
                .HasColumnName("host_listing_id")
                .IsRequired();

            entity.Property(b => b.StartTime)
                .HasColumnName("start_time")
                .IsRequired();

            entity.Property(b => b.EndTime)
                .HasColumnName("end_time")
                .IsRequired();

            entity.Property(b => b.Status)
                .HasColumnName("status")
                .HasDefaultValue(BookingStatuses.Confirmed)
                .IsRequired()
                .HasMaxLength(20);

            entity.Property(b => b.PricePerKwhSnapshot)
                .HasColumnName("price_per_kwh_snapshot")
                .HasColumnType("numeric(8,2)")
                .IsRequired();

            entity.Property(b => b.EstimatedKwh)
                .HasColumnName("estimated_kwh")
                .HasColumnType("numeric(8,2)")
                .IsRequired();

            entity.Property(b => b.EstimatedCost)
                .HasColumnName("estimated_cost")
                .HasColumnType("numeric(10,2)")
                .IsRequired();

            entity.Property(b => b.OtpHash)
                .HasColumnName("otp_hash");

            entity.Property(b => b.OtpExpiresAt)
                .HasColumnName("otp_expires_at");

            entity.Property(b => b.OtpAttempts)
                .HasColumnName("otp_attempts")
                .HasDefaultValue((short)0)
                .IsRequired();

            entity.Property(b => b.OtpVerifiedAt)
                .HasColumnName("otp_verified_at");

            entity.Property(b => b.CreatedAt)
                .HasColumnName("created_at")
                .HasDefaultValueSql("now()")
                .IsRequired();

            entity.Property(b => b.UpdatedAt)
                .HasColumnName("updated_at")
                .HasDefaultValueSql("now()")
                .IsRequired();

            entity.HasOne(b => b.Driver)
                .WithMany()
                .HasForeignKey(b => b.DriverId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(b => b.HostListing)
                .WithMany()
                .HasForeignKey(b => b.HostListingId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(b => new { b.DriverId, b.StartTime })
                .HasDatabaseName("ix_bookings_driver_start");

            entity.HasIndex(b => new { b.HostListingId, b.StartTime })
                .HasDatabaseName("ix_bookings_host_start");
        });

        modelBuilder.Entity<ChargingSession>(entity =>
        {
            entity.ToTable("charging_sessions", table =>
            {
                table.HasCheckConstraint(
                    "ck_charging_sessions_time_order",
                    "ended_at IS NULL OR ended_at >= started_at");
                table.HasCheckConstraint(
                    "ck_charging_sessions_units",
                    "units_kwh >= 0");
                table.HasCheckConstraint(
                    "ck_charging_sessions_total_cost",
                    "total_cost >= 0");
                table.HasCheckConstraint(
                    "ck_charging_sessions_confirmation",
                    "driver_confirmation_status IN ('pending', 'confirmed', 'disputed')");
                table.HasCheckConstraint(
                    "ck_charging_sessions_payment_mode",
                    "payment_mode = 'MOCK'");
                table.HasCheckConstraint(
                    "ck_charging_sessions_payment_status",
                    "payment_status IN ('pending', 'paid_mock')");
            });

            entity.HasKey(s => s.Id);

            entity.Property(s => s.Id)
                .HasColumnName("id")
                .HasDefaultValueSql("gen_random_uuid()");

            entity.Property(s => s.BookingId)
                .HasColumnName("booking_id")
                .IsRequired();

            entity.Property(s => s.StartedAt)
                .HasColumnName("started_at")
                .HasDefaultValueSql("now()")
                .IsRequired();

            entity.Property(s => s.EndedAt)
                .HasColumnName("ended_at");

            entity.Property(s => s.UnitsKwh)
                .HasColumnName("units_kwh")
                .HasColumnType("numeric(8,3)")
                .HasDefaultValue(0m)
                .IsRequired();

            entity.Property(s => s.UnitPriceSnapshot)
                .HasColumnName("unit_price_snapshot")
                .HasColumnType("numeric(8,2)")
                .IsRequired();

            entity.Property(s => s.TotalCost)
                .HasColumnName("total_cost")
                .HasColumnType("numeric(10,2)")
                .HasDefaultValue(0m)
                .IsRequired();

            entity.Property(s => s.TheoreticalMaxKwh)
                .HasColumnName("theoretical_max_kwh")
                .HasColumnType("numeric(8,3)")
                .HasDefaultValue(0m)
                .IsRequired();

            entity.Property(s => s.ExceedsTheoreticalMax)
                .HasColumnName("exceeds_theoretical_max")
                .HasDefaultValue(false)
                .IsRequired();

            entity.Property(s => s.DriverConfirmationStatus)
                .HasColumnName("driver_confirmation_status")
                .HasDefaultValue(ConfirmationStatuses.Pending)
                .IsRequired()
                .HasMaxLength(20);

            entity.Property(s => s.DisputeReason)
                .HasColumnName("dispute_reason")
                .HasMaxLength(500);

            entity.Property(s => s.DriverConfirmedAt)
                .HasColumnName("driver_confirmed_at");

            entity.Property(s => s.PaymentMode)
                .HasColumnName("payment_mode")
                .HasDefaultValue("MOCK")
                .IsRequired()
                .HasMaxLength(10);

            entity.Property(s => s.PaymentStatus)
                .HasColumnName("payment_status")
                .HasDefaultValue(PaymentStatuses.Pending)
                .IsRequired()
                .HasMaxLength(20);

            entity.Property(s => s.PaymentReference)
                .HasColumnName("payment_reference")
                .HasMaxLength(64);

            entity.Property(s => s.PaidAt)
                .HasColumnName("paid_at");

            entity.HasOne(s => s.Booking)
                .WithOne()
                .HasForeignKey<ChargingSession>(s => s.BookingId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(s => s.BookingId)
                .IsUnique()
                .HasDatabaseName("ix_charging_sessions_booking_unique");
        });

        modelBuilder.Entity<Rating>(entity =>
        {
            entity.ToTable("ratings", table =>
            {
                table.HasCheckConstraint(
                    "ck_ratings_score",
                    "score BETWEEN 1 AND 5");
            });

            entity.HasKey(r => r.Id);

            entity.Property(r => r.Id)
                .HasColumnName("id")
                .HasDefaultValueSql("gen_random_uuid()");

            entity.Property(r => r.BookingId)
                .HasColumnName("booking_id")
                .IsRequired();

            entity.Property(r => r.DriverId)
                .HasColumnName("driver_id")
                .IsRequired();

            entity.Property(r => r.HostListingId)
                .HasColumnName("host_listing_id")
                .IsRequired();

            entity.Property(r => r.Score)
                .HasColumnName("score")
                .IsRequired();

            entity.Property(r => r.Comment)
                .HasColumnName("comment")
                .HasMaxLength(1000);

            entity.Property(r => r.CreatedAt)
                .HasColumnName("created_at")
                .HasDefaultValueSql("now()")
                .IsRequired();

            entity.HasOne(r => r.Booking)
                .WithOne()
                .HasForeignKey<Rating>(r => r.BookingId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.Driver)
                .WithMany()
                .HasForeignKey(r => r.DriverId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.HostListing)
                .WithMany()
                .HasForeignKey(r => r.HostListingId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(r => r.BookingId)
                .IsUnique()
                .HasDatabaseName("ix_ratings_booking_unique");

            entity.HasIndex(r => new { r.HostListingId, r.CreatedAt })
                .HasDatabaseName("ix_ratings_host_created");
        });
    }
}
