namespace ChargeNanban.Api.Entities;

public static class ConfirmationStatuses
{
    public const string Pending = "pending";
    public const string Confirmed = "confirmed";
    public const string Disputed = "disputed";

    public static readonly string[] All = [Pending, Confirmed, Disputed];
}

public static class PaymentStatuses
{
    public const string Pending = "pending";
    public const string PaidMock = "paid_mock";

    public static readonly string[] All = [Pending, PaidMock];
}

public class ChargingSession
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BookingId { get; set; }
    public Booking? Booking { get; set; }

    public DateTimeOffset StartedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? EndedAt { get; set; }

    public decimal UnitsKwh { get; set; }
    public decimal UnitPriceSnapshot { get; set; }
    public decimal TotalCost { get; set; }

    public decimal TheoreticalMaxKwh { get; set; }
    public bool ExceedsTheoreticalMax { get; set; }

    public string DriverConfirmationStatus { get; set; } = ConfirmationStatuses.Pending;
    public string? DisputeReason { get; set; }
    public DateTimeOffset? DriverConfirmedAt { get; set; }

    public string PaymentMode { get; set; } = "MOCK";
    public string PaymentStatus { get; set; } = PaymentStatuses.Pending;
    public string? PaymentReference { get; set; }
    public DateTimeOffset? PaidAt { get; set; }
}
