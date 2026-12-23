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
[Route("api/ratings")]
public class RatingsController(AppDbContext dbContext) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("host/{hostListingId:guid}")]
    public async Task<IActionResult> GetForHost(Guid hostListingId, CancellationToken cancellationToken)
    {
        var ratings = await dbContext.Ratings
            .AsNoTracking()
            .Include(r => r.Driver)
            .Where(r => r.HostListingId == hostListingId)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);

        return Ok(ratings.Select(RatingResponse.FromEntity));
    }

    [Authorize]
    [HttpGet("booking/{bookingId:guid}")]
    public async Task<IActionResult> GetForBooking(Guid bookingId, CancellationToken cancellationToken)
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
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "You do not have access to this rating." });
        }

        var rating = await dbContext.Ratings
            .AsNoTracking()
            .Include(r => r.Driver)
            .FirstOrDefaultAsync(r => r.BookingId == bookingId, cancellationToken);

        if (rating is null)
        {
            return NotFound(new { message = "No rating submitted for this booking yet." });
        }

        return Ok(RatingResponse.FromEntity(rating));
    }

    [Authorize(Roles = UserRoles.Driver)]
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateRatingRequest request,
        CancellationToken cancellationToken)
    {
        var driverId = User.GetUserId();
        if (driverId is null)
        {
            return Unauthorized(new { message = "Invalid authentication token." });
        }

        var booking = await dbContext.Bookings
            .Include(b => b.HostListing)
            .Include(b => b.Driver)
            .FirstOrDefaultAsync(b => b.Id == request.BookingId, cancellationToken);

        if (booking is null)
        {
            return NotFound(new { message = "Booking not found." });
        }

        if (booking.DriverId != driverId.Value)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "You can only rate your own completed bookings." });
        }

        if (booking.Status != BookingStatuses.Completed)
        {
            return BadRequest(new { message = "Only completed bookings can be rated." });
        }

        var alreadyRated = await dbContext.Ratings
            .AnyAsync(r => r.BookingId == booking.Id, cancellationToken);

        if (alreadyRated)
        {
            return Conflict(new { message = "You have already rated this booking." });
        }

        var rating = new Rating
        {
            BookingId = booking.Id,
            DriverId = driverId.Value,
            HostListingId = booking.HostListingId,
            Score = request.Score,
            Comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim(),
            CreatedAt = DateTimeOffset.UtcNow
        };

        var useTransaction = dbContext.Database.IsNpgsql();
        await using var transaction = useTransaction
            ? await dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;

        dbContext.Ratings.Add(rating);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Conflict(new { message = "You have already rated this booking." });
        }

        // Recompute average rating from source-of-truth ratings table so it never drifts.
        var scores = await dbContext.Ratings
            .Where(r => r.HostListingId == booking.HostListingId)
            .Select(r => (int)r.Score)
            .ToListAsync(cancellationToken);

        var host = booking.HostListing!;
        host.RatingCount = scores.Count;
        host.AvgRating = scores.Count > 0 ? Math.Round((decimal)scores.Average(), 2) : 0m;
        host.UpdatedAt = DateTimeOffset.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);

        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        rating.Driver = booking.Driver;
        return StatusCode(StatusCodes.Status201Created, RatingResponse.FromEntity(rating));
    }
}
