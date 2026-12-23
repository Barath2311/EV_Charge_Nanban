namespace ChargeNanban.Api.Entities;

public class Rating
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BookingId { get; set; }
    public Booking? Booking { get; set; }

    public Guid DriverId { get; set; }
    public User? Driver { get; set; }

    public Guid HostListingId { get; set; }
    public HostListing? HostListing { get; set; }

    public short Score { get; set; }
    public string? Comment { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
