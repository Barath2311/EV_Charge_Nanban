using System.Globalization;
using ChargeNanban.Api.Data;
using ChargeNanban.Api.DTOs;
using ChargeNanban.Api.Entities;
using ChargeNanban.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ChargeNanban.Api.Controllers;

[ApiController]
[Authorize(Roles = UserRoles.Host)]
[Route("api/host/listings")]
public class HostListingsController(AppDbContext dbContext) : ControllerBase
{
    private const string DefaultTimezone = "Asia/Kolkata";

    [HttpGet]
    public async Task<IActionResult> GetMine(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        if (userId is null)
        {
            return Unauthorized(new { message = "Invalid authentication token." });
        }

        var listings = await dbContext.HostListings
            .AsNoTracking()
            .Where(h => h.OwnerId == userId.Value)
            .OrderByDescending(h => h.UpdatedAt)
            .ToListAsync(cancellationToken);

        return Ok(listings.Select(HostListingResponse.FromEntity));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        if (userId is null)
        {
            return Unauthorized(new { message = "Invalid authentication token." });
        }

        var listing = await dbContext.HostListings
            .AsNoTracking()
            .FirstOrDefaultAsync(h => h.Id == id, cancellationToken);

        if (listing is null)
        {
            return NotFound(new { message = "Host listing not found." });
        }

        if (listing.OwnerId != userId.Value)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "You do not own this listing." });
        }

        return Ok(HostListingResponse.FromEntity(listing));
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] UpsertHostListingRequest request,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        if (userId is null)
        {
            return Unauthorized(new { message = "Invalid authentication token." });
        }

        var validation = ValidateAndNormalize(request);
        if (validation.Error is not null)
        {
            return BadRequest(new { message = validation.Error });
        }

        var now = DateTimeOffset.UtcNow;
        var listing = new HostListing
        {
            OwnerId = userId.Value,
            Title = request.Title.Trim(),
            HostType = validation.HostType,
            Description = NormalizeOptionalText(request.Description),
            AddressLine = request.AddressLine.Trim(),
            City = request.City.Trim(),
            Location = GeoPointHelper.FromLatLon(request.Latitude, request.Longitude),
            ChargerKw = Math.Round(request.ChargerKw, 2),
            PlugType = validation.PlugType,
            PricePerKwh = Math.Round(request.PricePerKwh, 2),
            Is24Hours = request.Is24Hours,
            OpenTime = validation.OpenTime,
            CloseTime = validation.CloseTime,
            Timezone = validation.Timezone,
            IsActive = true,
            VerificationStatus = VerificationStatuses.Pending,
            CreatedAt = now,
            UpdatedAt = now
        };

        dbContext.HostListings.Add(listing);
        await dbContext.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(
            nameof(GetById),
            new { id = listing.Id },
            HostListingResponse.FromEntity(listing));
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpsertHostListingRequest request,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        if (userId is null)
        {
            return Unauthorized(new { message = "Invalid authentication token." });
        }

        var listing = await dbContext.HostListings
            .FirstOrDefaultAsync(h => h.Id == id, cancellationToken);

        if (listing is null)
        {
            return NotFound(new { message = "Host listing not found." });
        }

        if (listing.OwnerId != userId.Value)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "You do not own this listing." });
        }

        var validation = ValidateAndNormalize(request);
        if (validation.Error is not null)
        {
            return BadRequest(new { message = validation.Error });
        }

        var (oldLat, oldLon) = GeoPointHelper.ToLatLon(listing.Location);
        var trimmedAddress = request.AddressLine.Trim();
        var trimmedCity = request.City.Trim();
        var roundedKw = Math.Round(request.ChargerKw, 2);

        // Changing core physical/safety details requires fresh admin verification.
        var requiresReVerification =
            listing.HostType != validation.HostType ||
            listing.PlugType != validation.PlugType ||
            listing.ChargerKw != roundedKw ||
            listing.AddressLine != trimmedAddress ||
            listing.City != trimmedCity ||
            Math.Abs(oldLat - request.Latitude) > 0.0001 ||
            Math.Abs(oldLon - request.Longitude) > 0.0001;

        listing.Title = request.Title.Trim();
        listing.HostType = validation.HostType;
        listing.Description = NormalizeOptionalText(request.Description);
        listing.AddressLine = trimmedAddress;
        listing.City = trimmedCity;
        listing.Location = GeoPointHelper.FromLatLon(request.Latitude, request.Longitude);
        listing.ChargerKw = roundedKw;
        listing.PlugType = validation.PlugType;
        listing.PricePerKwh = Math.Round(request.PricePerKwh, 2);
        listing.Is24Hours = request.Is24Hours;
        listing.OpenTime = validation.OpenTime;
        listing.CloseTime = validation.CloseTime;
        listing.Timezone = validation.Timezone;
        listing.UpdatedAt = DateTimeOffset.UtcNow;

        if (requiresReVerification && listing.VerificationStatus != VerificationStatuses.Pending)
        {
            listing.VerificationStatus = VerificationStatuses.Pending;
            listing.VerifiedBy = null;
            listing.VerifiedAt = null;
            listing.RejectionReason = null;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return Ok(HostListingResponse.FromEntity(listing));
    }

    [HttpPatch("{id:guid}/status")]
    public async Task<IActionResult> ToggleStatus(
        Guid id,
        [FromBody] ToggleListingStatusRequest request,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        if (userId is null)
        {
            return Unauthorized(new { message = "Invalid authentication token." });
        }

        var listing = await dbContext.HostListings
            .FirstOrDefaultAsync(h => h.Id == id, cancellationToken);

        if (listing is null)
        {
            return NotFound(new { message = "Host listing not found." });
        }

        if (listing.OwnerId != userId.Value)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "You do not own this listing." });
        }

        listing.IsActive = request.IsActive;
        listing.UpdatedAt = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);

        return Ok(HostListingResponse.FromEntity(listing));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        if (userId is null)
        {
            return Unauthorized(new { message = "Invalid authentication token." });
        }

        var listing = await dbContext.HostListings
            .FirstOrDefaultAsync(h => h.Id == id, cancellationToken);

        if (listing is null)
        {
            return NotFound(new { message = "Host listing not found." });
        }

        if (listing.OwnerId != userId.Value)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "You do not own this listing." });
        }

        // Soft deactivate so past bookings and ratings stay intact.
        listing.IsActive = false;
        listing.UpdatedAt = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);

        return Ok(new { message = "Listing deactivated.", id = listing.Id });
    }

    private sealed record ValidatedListing(
        string? Error,
        string HostType,
        string PlugType,
        TimeOnly? OpenTime,
        TimeOnly? CloseTime,
        string Timezone);

    private static ValidatedListing ValidateAndNormalize(UpsertHostListingRequest request)
    {
        var hostType = request.HostType.Trim().ToLowerInvariant();
        if (!HostTypes.All.Contains(hostType))
        {
            return new ValidatedListing(
                $"Invalid hostType. Allowed values: {string.Join(", ", HostTypes.All)}.",
                "", "", null, null, DefaultTimezone);
        }

        var plugType = request.PlugType.Trim().ToLowerInvariant();
        if (!PlugTypes.All.Contains(plugType))
        {
            return new ValidatedListing(
                $"Invalid plugType. Allowed values: {string.Join(", ", PlugTypes.All)}.",
                "", "", null, null, DefaultTimezone);
        }

        var timezone = string.IsNullOrWhiteSpace(request.Timezone)
            ? DefaultTimezone
            : request.Timezone.Trim();

        if (request.Is24Hours)
        {
            return new ValidatedListing(null, hostType, plugType, null, null, timezone);
        }

        if (!TryParseTime(request.OpenTime, out var openTime) ||
            !TryParseTime(request.CloseTime, out var closeTime))
        {
            return new ValidatedListing(
                "OpenTime and CloseTime (HH:mm) are required when not open 24 hours.",
                "", "", null, null, DefaultTimezone);
        }

        if (openTime == closeTime)
        {
            return new ValidatedListing(
                "OpenTime and CloseTime cannot be identical. Enable 24-hour availability instead.",
                "", "", null, null, DefaultTimezone);
        }

        return new ValidatedListing(null, hostType, plugType, openTime, closeTime, timezone);
    }

    private static bool TryParseTime(string? value, out TimeOnly time) =>
        TimeOnly.TryParseExact(
            value?.Trim(),
            ["HH:mm", "H:mm", "HH:mm:ss"],
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out time);

    private static string? NormalizeOptionalText(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
