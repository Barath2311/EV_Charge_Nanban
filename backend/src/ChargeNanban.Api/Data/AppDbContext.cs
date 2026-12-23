using ChargeNanban.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace ChargeNanban.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<HostListing> HostListings => Set<HostListing>();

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
    }
}
