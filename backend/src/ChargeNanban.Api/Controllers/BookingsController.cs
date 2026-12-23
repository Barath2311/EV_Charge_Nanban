using ChargeNanban.Api.Data;
using ChargeNanban.Api.DTOs;
using ChargeNanban.Api.Entities;
using ChargeNanban.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ChargeNanban.Api.Controllers;

[ApiController]
[Route("api/bookings")]
public class BookingsController(AppDbContext dbContext) : ControllerBase
{
    private const string ExclusionViolationSqlState = "23P01";
    private static readonly TimeSpan MinSlotDuration = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan MaxSlotDuration = TimeSpan.FromHours(24);

    [AllowAnonymous]
    [HttpGet("/api/hosts/{hostListingId:guid}/booked-slots")]
    public async Task<IActionResult> GetBookedSlots(
        Guid hostListingId,
        [FromQuery] DateOnly? date = null,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = DateTimeOffset.UtcNow;
        await BookingExpiryHelper.ExpireOverdueBookingsAsync(dbContext, nowUtc, cancellationToken);

        var query = dbContext.Bookings
            .AsNoTracking()
            .Where(b =>
                b.HostListingId == hostListingId &&
                (b.Status == BookingStatuses.Confirmed || b.Status == BookingStatuses.Active));

        if (date.HasValue)
        {
            var hostTz = AvailabilityHelper.ResolveTimezone("Asia/Kolkata");
            var localStart = date.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
            var localEnd = date.Value.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
            var dayStartUtc = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(localStart, hostTz), TimeSpan.Zero);
            var dayEndUtc = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(localEnd, hostTz), TimeSpan.Zero);

            query = query.Where(b => b.StartTime < dayEndUtc && b.EndTime > dayStartUtc);
        }
        else
        {
            query = query.Where(b => b.EndTime > nowUtc);
        }

        var slots = await query
            .OrderBy(b => b.StartTime)
            .Select(b => new BusySlotResponse(b.StartTime, b.EndTime, b.Status))
            .ToListAsync(cancellationToken);

        return Ok(slots);
    }

    [Authorize(Roles = UserRoles.Driver)]
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateBookingRequest request,
        CancellationToken cancellationToken)
    {
        var driverId = User.GetUserId();
        if (driverId is null)
        {
            return Unauthorized(new { message = "Invalid authentication token." });
        }

        var startUtc = request.StartTime.ToUniversalTime();
        var endUtc = request.EndTime.ToUniversalTime();
        var nowUtc = DateTimeOffset.UtcNow;

        if (startUtc < nowUtc)
        {
            return BadRequest(new { message = "Cannot create a booking in the past." });
        }

        if (endUtc <= startUtc)
        {
            return BadRequest(new { message = "End time must be after start time." });
        }

        var duration = endUtc - startUtc;
        if (duration < MinSlotDuration || duration > MaxSlotDuration)
        {
            return BadRequest(new { message = "Booking duration must be between 15 minutes and 24 hours." });
        }

        var host = await dbContext.HostListings
            .FirstOrDefaultAsync(h => h.Id == request.HostListingId, cancellationToken);

        if (host is null)
        {
            return NotFound(new { message = "Host listing not found." });
        }

        if (host.VerificationStatus != VerificationStatuses.Verified || !host.IsActive)
        {
            return BadRequest(new { message = "This host listing is not currently available for booking." });
        }

        if (!AvailabilityHelper.IsWindowWithinHours(host, startUtc, endUtc))
        {
            return BadRequest(new
            {
                message = host.Is24Hours
                    ? "Invalid booking window."
                    : $"Requested slot falls outside host operating hours ({host.OpenTime:HH\\:mm}–{host.CloseTime:HH\\:mm} {host.Timezone})."
            });
        }

        // Release any confirmed bookings that crossed the 15-minute no-show cutoff.
        await BookingExpiryHelper.ExpireOverdueBookingsAsync(dbContext, nowUtc, cancellationToken);

        var priceSnapshot = host.PricePerKwh;
        var estimatedKwh = Math.Round(request.EstimatedKwh, 2);
        var estimatedCost = Math.Round(estimatedKwh * priceSnapshot, 2);

        var booking = new Booking
        {
            DriverId = driverId.Value,
            HostListingId = host.Id,
            StartTime = startUtc,
            EndTime = endUtc,
            Status = BookingStatuses.Confirmed,
            PricePerKwhSnapshot = priceSnapshot,
            EstimatedKwh = estimatedKwh,
            EstimatedCost = estimatedCost,
            CreatedAt = nowUtc,
            UpdatedAt = nowUtc
        };

        dbContext.Bookings.Add(booking);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is PostgresException { SqlState: ExclusionViolationSqlState })
        {
            return Conflict(new
            {
                message = "This time slot overlaps an existing confirmed or active booking. Please choose another slot."
            });
        }

        // Populate navigation properties using tracked entities so EF's identity map stays consistent.
        booking.HostListing = host;
        booking.Driver = await dbContext.Users
            .FirstOrDefaultAsync(u => u.Id == driverId.Value, cancellationToken);

        return CreatedAtAction(
            nameof(GetById),
            new { id = booking.Id },
            BookingResponse.FromEntity(booking, revealExactAddress: true));
    }

    [Authorize(Roles = UserRoles.Driver)]
    [HttpGet("mine")]
    public async Task<IActionResult> GetMine(CancellationToken cancellationToken)
    {
        var driverId = User.GetUserId();
        if (driverId is null)
        {
            return Unauthorized(new { message = "Invalid authentication token." });
        }

        await BookingExpiryHelper.ExpireOverdueBookingsAsync(dbContext, DateTimeOffset.UtcNow, cancellationToken);

        var bookings = await dbContext.Bookings
            .AsNoTracking()
            .Include(b => b.HostListing)
            .Include(b => b.Driver)
            .Where(b => b.DriverId == driverId.Value)
            .OrderByDescending(b => b.StartTime)
            .ToListAsync(cancellationToken);

        return Ok(bookings.Select(b => BookingResponse.FromEntity(
            b,
            revealExactAddress: b.Status is BookingStatuses.Confirmed or BookingStatuses.Active or BookingStatuses.Completed)));
    }

    [Authorize(Roles = UserRoles.Host)]
    [HttpGet("host")]
    public async Task<IActionResult> GetForHost(CancellationToken cancellationToken)
    {
        var hostOwnerId = User.GetUserId();
        if (hostOwnerId is null)
        {
            return Unauthorized(new { message = "Invalid authentication token." });
        }

        await BookingExpiryHelper.ExpireOverdueBookingsAsync(dbContext, DateTimeOffset.UtcNow, cancellationToken);

        var bookings = await dbContext.Bookings
            .AsNoTracking()
            .Include(b => b.HostListing)
            .Include(b => b.Driver)
            .Where(b => b.HostListing!.OwnerId == hostOwnerId.Value)
            .OrderByDescending(b => b.StartTime)
            .ToListAsync(cancellationToken);

        return Ok(bookings.Select(b => BookingResponse.FromEntity(b, revealExactAddress: true)));
    }

    [Authorize]
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var role = User.GetUserRole();
        if (userId is null)
        {
            return Unauthorized(new { message = "Invalid authentication token." });
        }

        await BookingExpiryHelper.ExpireOverdueBookingsAsync(dbContext, DateTimeOffset.UtcNow, cancellationToken);

        var booking = await dbContext.Bookings
            .AsNoTracking()
            .Include(b => b.HostListing)
            .Include(b => b.Driver)
            .FirstOrDefaultAsync(b => b.Id == id, cancellationToken);

        if (booking is null)
        {
            return NotFound(new { message = "Booking not found." });
        }

        var isDriver = booking.DriverId == userId.Value;
        var isHostOwner = booking.HostListing?.OwnerId == userId.Value;
        var isAdmin = role == UserRoles.Admin;

        if (!isDriver && !isHostOwner && !isAdmin)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "You do not have access to this booking." });
        }

        var revealAddress = isHostOwner || isAdmin ||
            booking.Status is BookingStatuses.Confirmed or BookingStatuses.Active or BookingStatuses.Completed;

        return Ok(BookingResponse.FromEntity(booking, revealExactAddress: revealAddress));
    }

    [Authorize(Roles = UserRoles.Driver)]
    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var driverId = User.GetUserId();
        if (driverId is null)
        {
            return Unauthorized(new { message = "Invalid authentication token." });
        }

        var booking = await dbContext.Bookings
            .Include(b => b.HostListing)
            .Include(b => b.Driver)
            .FirstOrDefaultAsync(b => b.Id == id, cancellationToken);

        if (booking is null)
        {
            return NotFound(new { message = "Booking not found." });
        }

        if (booking.DriverId != driverId.Value)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "You can only cancel your own bookings." });
        }

        if (booking.Status != BookingStatuses.Confirmed)
        {
            return BadRequest(new { message = $"Only confirmed bookings can be cancelled (current status: {booking.Status})." });
        }

        booking.Status = BookingStatuses.Cancelled;
        booking.UpdatedAt = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);

        return Ok(BookingResponse.FromEntity(booking, revealExactAddress: false));
    }
}
