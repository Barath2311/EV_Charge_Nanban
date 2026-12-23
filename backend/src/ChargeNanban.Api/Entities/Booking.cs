namespace ChargeNanban.Api.Entities;

public static class BookingStatuses
{
    public const string Confirmed = "confirmed";
    public const string Active = "active";
    public const string Completed = "completed";
    public const string Cancelled = "cancelled";
    public const string Expired = "expired";

    public static readonly string[] All = [Confirmed, Active, Completed, Cancelled, Expired];
}

public class Booking
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DriverId { get; set; }
    public User? Driver { get; set; }

    public Guid HostListingId { get; set; }
    public HostListing? HostListing { get; set; }

    public DateTimeOffset StartTime { get; set; }
    public DateTimeOffset EndTime { get; set; }
    public string Status { get; set; } = BookingStatuses.Confirmed;

    // Price snapshot at booking time so later host edits cannot alter existing bookings.
    public decimal PricePerKwhSnapshot { get; set; }
    public decimal EstimatedKwh { get; set; }
    public decimal EstimatedCost { get; set; }

    // OTP columns (HMAC-SHA256 digest stored in Phase 8 — never plain text).
    public string? OtpHash { get; set; }
    public DateTimeOffset? OtpExpiresAt { get; set; }
    public short OtpAttempts { get; set; }
    public DateTimeOffset? OtpVerifiedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
