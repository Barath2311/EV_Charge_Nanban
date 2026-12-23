using System.ComponentModel.DataAnnotations;
using ChargeNanban.Api.Entities;

namespace ChargeNanban.Api.DTOs;

public record GenerateOtpResponse(
    Guid BookingId,
    string Otp,
    DateTimeOffset ExpiresAt,
    string Note);

public record StartSessionRequest(
    [Required] Guid BookingId,
    [Required, RegularExpression(@"^\d{6}$", ErrorMessage = "OTP must be exactly 6 digits.")] string Otp);

public record EndSessionRequest(
    [Range(0, 500)] decimal UnitsKwh);

public record DisputeUnitsRequest(
    [Required, StringLength(500, MinimumLength = 5)] string Reason);

public record ChargingSessionResponse(
    Guid Id,
    Guid BookingId,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    double DurationMinutes,
    decimal UnitsKwh,
    decimal UnitPriceSnapshot,
    decimal TotalCost,
    decimal TheoreticalMaxKwh,
    bool ExceedsTheoreticalMax,
    string? WarningMessage,
    string DriverConfirmationStatus,
    string? DisputeReason,
    DateTimeOffset? DriverConfirmedAt,
    string PaymentMode,
    string PaymentStatus,
    string? PaymentReference,
    DateTimeOffset? PaidAt)
{
    public static ChargingSessionResponse FromEntity(ChargingSession session)
    {
        var endRef = session.EndedAt ?? DateTimeOffset.UtcNow;
        var durationMinutes = Math.Max(0.0, Math.Round((endRef - session.StartedAt).TotalMinutes, 1));
        var warning = session.ExceedsTheoreticalMax
            ? $"Entered units ({session.UnitsKwh} kWh) exceed theoretical max ({session.TheoreticalMaxKwh} kWh) based on charger kW × session hours. Please double-check before confirming."
            : null;

        return new ChargingSessionResponse(
            session.Id,
            session.BookingId,
            session.StartedAt,
            session.EndedAt,
            durationMinutes,
            session.UnitsKwh,
            session.UnitPriceSnapshot,
            session.TotalCost,
            session.TheoreticalMaxKwh,
            session.ExceedsTheoreticalMax,
            warning,
            session.DriverConfirmationStatus,
            session.DisputeReason,
            session.DriverConfirmedAt,
            session.PaymentMode,
            session.PaymentStatus,
            session.PaymentReference,
            session.PaidAt);
    }
}
