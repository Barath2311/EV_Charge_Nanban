namespace ChargeNanban.Api.Entities;

public static class HostTypes
{
    public const string Hotel = "hotel";
    public const string Restaurant = "restaurant";
    public const string Market = "market";
    public const string Home = "home";

    public static readonly string[] All = [Hotel, Restaurant, Market, Home];
}

public static class PlugTypes
{
    public const string Type2 = "type2";
    public const string Ccs2 = "ccs2";
    public const string BharatAc001 = "bharat_ac001";
    public const string BharatDc001 = "bharat_dc001";
    public const string GbT = "gb_t";
    public const string Wall15A = "wall_15a";

    public static readonly string[] All = [Type2, Ccs2, BharatAc001, BharatDc001, GbT, Wall15A];
}

public static class VerificationStatuses
{
    public const string Pending = "pending";
    public const string Verified = "verified";
    public const string Rejected = "rejected";

    public static readonly string[] All = [Pending, Verified, Rejected];
}

public class HostListing
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId { get; set; }
    public User? Owner { get; set; }

    public string Title { get; set; } = string.Empty;
    public string HostType { get; set; } = HostTypes.Home;
    public string? Description { get; set; }
    public string AddressLine { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;

    /// <summary>
    /// PostGIS geography(Point, 4326). Coordinates are stored as (X = Longitude, Y = Latitude).
    /// </summary>
    public NetTopologySuite.Geometries.Point Location { get; set; } = null!;

    public decimal ChargerKw { get; set; }
    public string PlugType { get; set; } = PlugTypes.Type2;
    public decimal PricePerKwh { get; set; }

    public bool Is24Hours { get; set; }
    public TimeOnly? OpenTime { get; set; }
    public TimeOnly? CloseTime { get; set; }
    public string Timezone { get; set; } = "Asia/Kolkata";

    public bool IsActive { get; set; } = true;
    public string VerificationStatus { get; set; } = VerificationStatuses.Pending;
    public Guid? VerifiedBy { get; set; }
    public User? VerifiedByUser { get; set; }
    public DateTimeOffset? VerifiedAt { get; set; }
    public string? RejectionReason { get; set; }

    public decimal AvgRating { get; set; }
    public int RatingCount { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
