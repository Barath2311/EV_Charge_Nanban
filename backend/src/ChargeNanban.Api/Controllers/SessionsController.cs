using System.Security.Cryptography;
using ChargeNanban.Api.Data;
using ChargeNanban.Api.DTOs;
using ChargeNanban.Api.Entities;
using ChargeNanban.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ChargeNanban.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/sessions")]
public class SessionsController(
    AppDbContext dbContext,
    OtpService otpService) : ControllerBase
{
    [Authorize(Roles = UserRoles.Driver)]
    [HttpPost("/api/bookings/{bookingId:guid}/show-otp")]
    public async Task<IActionResult> ShowOtp(Guid bookingId, CancellationToken cancellationToken)
    {
        var driverId = User.GetUserId();
        if (driverId is null)
        {
            return Unauthorized(new { message = "Invalid authentication token." });
        }

        var nowUtc = DateTimeOffset.UtcNow;
        await BookingExpiryHelper.ExpireOverdueBookingsAsync(dbContext, nowUtc, cancellationToken);

        var booking = await dbContext.Bookings
            .FirstOrDefaultAsync(b => b.Id == bookingId, cancellationToken);

        if (booking is null)
        {
            return NotFound(new { message = "Booking not found." });
        }

        if (booking.DriverId != driverId.Value)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "You can only generate an OTP for your own booking." });
        }

        if (booking.Status != BookingStatuses.Confirmed || booking.OtpVerifiedAt is not null)
        {
            return BadRequest(new { message = $"OTP is not available for this booking (status: {booking.Status})." });
        }

        var openAt = booking.StartTime - TimeSpan.FromMinutes(otpService.OpenMinutesBeforeStart);
        var noShowCutoff = booking.StartTime + BookingExpiryHelper.NoShowGracePeriod;

        if (nowUtc < openAt)
        {
            return BadRequest(new
            {
                message = $"OTP can be generated starting {otpService.OpenMinutesBeforeStart} minutes before your slot starts."
            });
        }

        if (nowUtc > noShowCutoff)
        {
            return BadRequest(new { message = "This booking has passed the 15-minute no-show cutoff." });
        }

        var plainOtp = otpService.GenerateOtpCode();
        var expiresAt = noShowCutoff < nowUtc.AddMinutes(15) ? noShowCutoff : nowUtc.AddMinutes(15);

        // Store ONLY HMAC-SHA256 digest (bound to bookingId + server secret), never plain text.
        booking.OtpHash = otpService.ComputeHmac(booking.Id, plainOtp);
        booking.OtpExpiresAt = expiresAt;
        booking.OtpAttempts = 0;
        booking.UpdatedAt = nowUtc;

        await dbContext.SaveChangesAsync(cancellationToken);

        return Ok(new GenerateOtpResponse(
            booking.Id,
            plainOtp,
            expiresAt,
            "Read this 6-digit OTP to your host to start charging. It is stored only as an HMAC hash and will not be shown again after leaving this view."));
    }

    [Authorize(Roles = UserRoles.Host)]
    [HttpPost("start")]
    public async Task<IActionResult> StartSession(
        [FromBody] StartSessionRequest request,
        CancellationToken cancellationToken)
    {
        var hostOwnerId = User.GetUserId();
        if (hostOwnerId is null)
        {
            return Unauthorized(new { message = "Invalid authentication token." });
        }

        var nowUtc = DateTimeOffset.UtcNow;
        await BookingExpiryHelper.ExpireOverdueBookingsAsync(dbContext, nowUtc, cancellationToken);

        var booking = await dbContext.Bookings
            .Include(b => b.HostListing)
            .FirstOrDefaultAsync(b => b.Id == request.BookingId, cancellationToken);

        if (booking is null)
        {
            return NotFound(new { message = "Booking not found." });
        }

        if (booking.HostListing?.OwnerId != hostOwnerId.Value)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "You can only start sessions on your own listings." });
        }

        if (booking.Status != BookingStatuses.Confirmed)
        {
            return BadRequest(new { message = $"Booking cannot be started (current status: {booking.Status})." });
        }

        if (booking.OtpHash is null || booking.OtpExpiresAt is null)
        {
            return BadRequest(new { message = "Driver has not generated an OTP yet. Ask the driver to tap 'Show OTP'." });
        }

        if (nowUtc > booking.OtpExpiresAt.Value)
        {
            return BadRequest(new { message = "OTP has expired. Ask the driver to generate a new OTP if still within the 15-minute window." });
        }

        if (booking.OtpAttempts >= otpService.MaxAttempts)
        {
            return StatusCode(StatusCodes.Status429TooManyRequests, new
            {
                message = "Too many invalid OTP attempts. Ask the driver to generate a new OTP."
            });
        }

        if (!otpService.VerifyOtp(booking.Id, request.Otp, booking.OtpHash))
        {
            booking.OtpAttempts++;
            booking.UpdatedAt = nowUtc;
            await dbContext.SaveChangesAsync(cancellationToken);

            var remaining = Math.Max(0, otpService.MaxAttempts - booking.OtpAttempts);
            return BadRequest(new { message = $"Invalid OTP. Attempts remaining: {remaining}." });
        }

        booking.OtpVerifiedAt = nowUtc;
        booking.OtpHash = null; // One-time use: clear hash immediately after verification.
        booking.Status = BookingStatuses.Active;
        booking.UpdatedAt = nowUtc;

        var session = new ChargingSession
        {
            BookingId = booking.Id,
            StartedAt = nowUtc,
            UnitPriceSnapshot = booking.PricePerKwhSnapshot,
            DriverConfirmationStatus = ConfirmationStatuses.Pending,
            PaymentMode = "MOCK",
            PaymentStatus = PaymentStatuses.Pending
        };

        dbContext.ChargingSessions.Add(session);
        await dbContext.SaveChangesAsync(cancellationToken);

        return StatusCode(StatusCodes.Status201Created, ChargingSessionResponse.FromEntity(session));
    }

    [Authorize(Roles = UserRoles.Host)]
    [HttpPost("{bookingId:guid}/end")]
    public async Task<IActionResult> EndSession(
        Guid bookingId,
        [FromBody] EndSessionRequest request,
        CancellationToken cancellationToken)
    {
        var hostOwnerId = User.GetUserId();
        if (hostOwnerId is null)
        {
            return Unauthorized(new { message = "Invalid authentication token." });
        }

        var booking = await dbContext.Bookings
            .Include(b => b.HostListing)
            .FirstOrDefaultAsync(b => b.Id == bookingId, cancellationToken);

        if (booking is null)
        {
            return NotFound(new { message = "Booking not found." });
        }

        if (booking.HostListing?.OwnerId != hostOwnerId.Value)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "You can only end sessions on your own listings." });
        }

        var session = await dbContext.ChargingSessions
            .FirstOrDefaultAsync(s => s.BookingId == bookingId, cancellationToken);

        if (session is null)
        {
            return NotFound(new { message = "No active charging session found for this booking." });
        }

        if (session.EndedAt is not null)
        {
            return BadRequest(new { message = "This charging session has already ended." });
        }

        var nowUtc = DateTimeOffset.UtcNow;
        var units = Math.Round(request.UnitsKwh, 3);
        var sessionHours = Math.Max(0.0, (nowUtc - session.StartedAt).TotalHours);
        var theoreticalMax = Math.Round(booking.HostListing.ChargerKw * (decimal)sessionHours, 3);
        var exceedsMax = units > theoreticalMax + 0.05m;

        session.EndedAt = nowUtc;
        session.UnitsKwh = units;
        session.TotalCost = Math.Round(units * session.UnitPriceSnapshot, 2);
        session.TheoreticalMaxKwh = theoreticalMax;
        session.ExceedsTheoreticalMax = exceedsMax;
        session.DriverConfirmationStatus = ConfirmationStatuses.Pending;
        session.DisputeReason = null;

        booking.Status = BookingStatuses.Completed;
        booking.UpdatedAt = nowUtc;

        await dbContext.SaveChangesAsync(cancellationToken);

        return Ok(ChargingSessionResponse.FromEntity(session));
    }

    [Authorize(Roles = UserRoles.Driver)]
    [HttpPost("{bookingId:guid}/confirm-units")]
    public async Task<IActionResult> ConfirmUnits(Guid bookingId, CancellationToken cancellationToken)
    {
        var driverId = User.GetUserId();
        if (driverId is null)
        {
            return Unauthorized(new { message = "Invalid authentication token." });
        }

        var (error, session) = await LoadDriverSessionAsync(bookingId, driverId.Value, cancellationToken);
        if (error is not null)
        {
            return error;
        }

        if (session!.EndedAt is null)
        {
            return BadRequest(new { message = "Cannot confirm units until the host ends the charging session." });
        }

        if (session.PaymentStatus == PaymentStatuses.PaidMock)
        {
            return BadRequest(new { message = "This session has already been paid." });
        }

        session.DriverConfirmationStatus = ConfirmationStatuses.Confirmed;
        session.DisputeReason = null;
        session.DriverConfirmedAt = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);

        return Ok(ChargingSessionResponse.FromEntity(session));
    }

    [Authorize(Roles = UserRoles.Driver)]
    [HttpPost("{bookingId:guid}/dispute-units")]
    public async Task<IActionResult> DisputeUnits(
        Guid bookingId,
        [FromBody] DisputeUnitsRequest request,
        CancellationToken cancellationToken)
    {
        var driverId = User.GetUserId();
        if (driverId is null)
        {
            return Unauthorized(new { message = "Invalid authentication token." });
        }

        var trimmedReason = request.Reason.Trim();
        if (trimmedReason.Length < 5)
        {
            return BadRequest(new { message = "Please describe the dispute (at least 5 characters)." });
        }

        var (error, session) = await LoadDriverSessionAsync(bookingId, driverId.Value, cancellationToken);
        if (error is not null)
        {
            return error;
        }

        if (session!.EndedAt is null)
        {
            return BadRequest(new { message = "Cannot dispute units until the host ends the charging session." });
        }

        if (session.PaymentStatus == PaymentStatuses.PaidMock)
        {
            return BadRequest(new { message = "Cannot dispute a session that has already been paid." });
        }

        session.DriverConfirmationStatus = ConfirmationStatuses.Disputed;
        session.DisputeReason = trimmedReason;
        session.DriverConfirmedAt = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);

        return Ok(ChargingSessionResponse.FromEntity(session));
    }

    [Authorize(Roles = UserRoles.Driver)]
    [HttpPost("{bookingId:guid}/pay-mock")]
    public async Task<IActionResult> PayMock(Guid bookingId, CancellationToken cancellationToken)
    {
        var driverId = User.GetUserId();
        if (driverId is null)
        {
            return Unauthorized(new { message = "Invalid authentication token." });
        }

        var (error, session) = await LoadDriverSessionAsync(bookingId, driverId.Value, cancellationToken);
        if (error is not null)
        {
            return error;
        }

        if (session!.EndedAt is null)
        {
            return BadRequest(new { message = "Session has not ended yet." });
        }

        if (session.DriverConfirmationStatus != ConfirmationStatuses.Confirmed)
        {
            return BadRequest(new
            {
                message = "Please confirm the meter units before completing MOCK payment."
            });
        }

        if (session.PaymentStatus == PaymentStatuses.PaidMock)
        {
            return Conflict(new { message = "MOCK payment has already been completed for this session." });
        }

        var refBytes = RandomNumberGenerator.GetBytes(4);
        session.PaymentMode = "MOCK";
        session.PaymentStatus = PaymentStatuses.PaidMock;
        session.PaymentReference = $"MOCK-{DateTime.UtcNow:yyyyMMdd}-{Convert.ToHexString(refBytes)}";
        session.PaidAt = DateTimeOffset.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);

        return Ok(ChargingSessionResponse.FromEntity(session));
    }

    [HttpGet("by-booking/{bookingId:guid}")]
    public async Task<IActionResult> GetByBooking(Guid bookingId, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var role = User.GetUserRole();
        if (userId is null)
        {
            return Unauthorized(new { message = "Invalid authentication token." });
        }

        var booking = await dbContext.Bookings
            .AsNoTracking()
            .Include(b => b.HostListing)
            .FirstOrDefaultAsync(b => b.Id == bookingId, cancellationToken);

        if (booking is null)
        {
            return NotFound(new { message = "Booking not found." });
        }

        var isAllowed =
            booking.DriverId == userId.Value ||
            booking.HostListing?.OwnerId == userId.Value ||
            role == UserRoles.Admin;

        if (!isAllowed)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "You do not have access to this session." });
        }

        var session = await dbContext.ChargingSessions
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.BookingId == bookingId, cancellationToken);

        if (session is null)
        {
            return NotFound(new { message = "No charging session started for this booking yet." });
        }

        return Ok(ChargingSessionResponse.FromEntity(session));
    }

    private async Task<(IActionResult? Error, ChargingSession? Session)> LoadDriverSessionAsync(
        Guid bookingId,
        Guid driverId,
        CancellationToken cancellationToken)
    {
        var booking = await dbContext.Bookings
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == bookingId, cancellationToken);

        if (booking is null)
        {
            return (NotFound(new { message = "Booking not found." }), null);
        }

        if (booking.DriverId != driverId)
        {
            return (StatusCode(StatusCodes.Status403Forbidden, new { message = "You can only manage your own charging session." }), null);
        }

        var session = await dbContext.ChargingSessions
            .FirstOrDefaultAsync(s => s.BookingId == bookingId, cancellationToken);

        if (session is null)
        {
            return (NotFound(new { message = "No charging session found for this booking." }), null);
        }

        return (null, session);
    }
}
