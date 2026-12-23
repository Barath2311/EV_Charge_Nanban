using ChargeNanban.Api.Data;
using ChargeNanban.Api.DTOs;
using ChargeNanban.Api.Entities;
using ChargeNanban.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ChargeNanban.Api.Controllers;

[ApiController]
[Authorize(Roles = UserRoles.Admin)]
[Route("api/admin/hosts")]
public class AdminHostsController(AppDbContext dbContext) : ControllerBase
{
    [HttpGet("summary")]
    public async Task<IActionResult> GetSummary(CancellationToken cancellationToken)
    {
        var counts = await dbContext.HostListings
            .AsNoTracking()
            .GroupBy(h => h.VerificationStatus)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var pending = counts.FirstOrDefault(c => c.Status == VerificationStatuses.Pending)?.Count ?? 0;
        var verified = counts.FirstOrDefault(c => c.Status == VerificationStatuses.Verified)?.Count ?? 0;
        var rejected = counts.FirstOrDefault(c => c.Status == VerificationStatuses.Rejected)?.Count ?? 0;

        return Ok(new AdminHostSummaryResponse(pending, verified, rejected, pending + verified + rejected));
    }

    [HttpGet]
    public async Task<IActionResult> GetListings(
        [FromQuery] string status = VerificationStatuses.Pending,
        CancellationToken cancellationToken = default)
    {
        var normalized = status.Trim().ToLowerInvariant();
        if (normalized != "all" && !VerificationStatuses.All.Contains(normalized))
        {
            return BadRequest(new
            {
                message = "Invalid status filter. Allowed values: pending, verified, rejected, all."
            });
        }

        IQueryable<HostListing> query = dbContext.HostListings
            .AsNoTracking()
            .Include(h => h.Owner);

        if (normalized != "all")
        {
            query = query.Where(h => h.VerificationStatus == normalized);
        }

        // Oldest first for pending (fair FIFO review queue); newest updated first otherwise.
        query = normalized == VerificationStatuses.Pending
            ? query.OrderBy(h => h.CreatedAt)
            : query.OrderByDescending(h => h.UpdatedAt);

        var listings = await query.ToListAsync(cancellationToken);
        return Ok(listings.Select(AdminHostListingResponse.FromEntity));
    }

    [HttpPost("{id:guid}/approve")]
    public async Task<IActionResult> Approve(Guid id, CancellationToken cancellationToken)
    {
        var adminId = User.GetUserId();
        if (adminId is null)
        {
            return Unauthorized(new { message = "Invalid authentication token." });
        }

        var listing = await dbContext.HostListings
            .Include(h => h.Owner)
            .FirstOrDefaultAsync(h => h.Id == id, cancellationToken);

        if (listing is null)
        {
            return NotFound(new { message = "Host listing not found." });
        }

        var now = DateTimeOffset.UtcNow;
        listing.VerificationStatus = VerificationStatuses.Verified;
        listing.VerifiedBy = adminId.Value;
        listing.VerifiedAt = now;
        listing.RejectionReason = null;
        listing.UpdatedAt = now;

        await dbContext.SaveChangesAsync(cancellationToken);
        return Ok(AdminHostListingResponse.FromEntity(listing));
    }

    [HttpPost("{id:guid}/reject")]
    public async Task<IActionResult> Reject(
        Guid id,
        [FromBody] RejectHostListingRequest request,
        CancellationToken cancellationToken)
    {
        var adminId = User.GetUserId();
        if (adminId is null)
        {
            return Unauthorized(new { message = "Invalid authentication token." });
        }

        var trimmedReason = request.Reason.Trim();
        if (trimmedReason.Length < 5)
        {
            return BadRequest(new { message = "Please provide a clear rejection reason (at least 5 characters)." });
        }

        var listing = await dbContext.HostListings
            .Include(h => h.Owner)
            .FirstOrDefaultAsync(h => h.Id == id, cancellationToken);

        if (listing is null)
        {
            return NotFound(new { message = "Host listing not found." });
        }

        var now = DateTimeOffset.UtcNow;
        listing.VerificationStatus = VerificationStatuses.Rejected;
        listing.VerifiedBy = adminId.Value;
        listing.VerifiedAt = now;
        listing.RejectionReason = trimmedReason;
        listing.UpdatedAt = now;

        await dbContext.SaveChangesAsync(cancellationToken);
        return Ok(AdminHostListingResponse.FromEntity(listing));
    }
}
