using System.Security.Claims;
using ChargeNanban.Api.Controllers;
using ChargeNanban.Api.Data;
using ChargeNanban.Api.DTOs;
using ChargeNanban.Api.Entities;
using ChargeNanban.Api.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ChargeNanban.Tests.Unit;

public class AdminHostsTests
{
    private static AppDbContext CreateInMemoryDb() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options);

    private static AdminHostsController CreateController(AppDbContext db, Guid adminId)
    {
        var identity = new ClaimsIdentity(
        [
            new Claim("sub", adminId.ToString()),
            new Claim("role", UserRoles.Admin)
        ], "TestAuth");

        return new AdminHostsController(db)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
            }
        };
    }

    private static async Task<(User Owner, HostListing Listing)> SeedListingAsync(
        AppDbContext db,
        string status = VerificationStatuses.Pending,
        string title = "Stay Inn Charger",
        string? rejectionReason = null)
    {
        var owner = new User
        {
            FullName = "Meena Host",
            Email = $"meena-{Guid.NewGuid():N}@example.com",
            PasswordHash = "hashed",
            Role = UserRoles.Host
        };
        var listing = new HostListing
        {
            OwnerId = owner.Id,
            Owner = owner,
            Title = title,
            HostType = HostTypes.Hotel,
            AddressLine = "25 Mount Road",
            City = "Chennai",
            Location = GeoPointHelper.FromLatLon(13.06, 80.25),
            ChargerKw = 11m,
            PlugType = PlugTypes.Type2,
            PricePerKwh = 15m,
            Is24Hours = true,
            VerificationStatus = status,
            RejectionReason = rejectionReason
        };

        db.Users.Add(owner);
        db.HostListings.Add(listing);
        await db.SaveChangesAsync();
        return (owner, listing);
    }

    [Fact]
    public async Task GetListings_FiltersByStatusAndIncludesOwnerInfo()
    {
        await using var db = CreateInMemoryDb();
        var (owner, _) = await SeedListingAsync(db, VerificationStatuses.Pending, "Pending Charger");
        await SeedListingAsync(db, VerificationStatuses.Verified, "Verified Charger");

        var controller = CreateController(db, Guid.NewGuid());
        var result = Assert.IsType<OkObjectResult>(
            await controller.GetListings(VerificationStatuses.Pending, CancellationToken.None));

        var items = Assert.IsAssignableFrom<IEnumerable<AdminHostListingResponse>>(result.Value).ToList();
        Assert.Single(items);
        Assert.Equal("Pending Charger", items[0].Title);
        Assert.Equal(owner.Email, items[0].OwnerEmail);
        Assert.Equal(owner.FullName, items[0].OwnerName);
    }

    [Fact]
    public async Task GetListings_RejectsInvalidStatusFilter()
    {
        await using var db = CreateInMemoryDb();
        var controller = CreateController(db, Guid.NewGuid());

        var result = await controller.GetListings("approved", CancellationToken.None);
        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task Approve_SetsVerifiedMetadata_AndClearsRejectionReason()
    {
        await using var db = CreateInMemoryDb();
        var adminId = Guid.NewGuid();
        var (_, listing) = await SeedListingAsync(
            db,
            VerificationStatuses.Rejected,
            rejectionReason: "Pin was wrong");

        var controller = CreateController(db, adminId);
        var result = Assert.IsType<OkObjectResult>(
            await controller.Approve(listing.Id, CancellationToken.None));

        var dto = Assert.IsType<AdminHostListingResponse>(result.Value);
        Assert.Equal(VerificationStatuses.Verified, dto.VerificationStatus);
        Assert.Equal(adminId, dto.VerifiedBy);
        Assert.NotNull(dto.VerifiedAt);
        Assert.Null(dto.RejectionReason);
    }

    [Fact]
    public async Task Reject_StoresReasonAndAdminMetadata()
    {
        await using var db = CreateInMemoryDb();
        var adminId = Guid.NewGuid();
        var (_, listing) = await SeedListingAsync(db, VerificationStatuses.Pending);

        var controller = CreateController(db, adminId);
        var badResult = await controller.Reject(
            listing.Id,
            new RejectHostListingRequest("  no  "),
            CancellationToken.None);
        Assert.IsType<BadRequestObjectResult>(badResult);

        var okResult = Assert.IsType<OkObjectResult>(
            await controller.Reject(
                listing.Id,
                new RejectHostListingRequest("Address does not match map pin."),
                CancellationToken.None));

        var dto = Assert.IsType<AdminHostListingResponse>(okResult.Value);
        Assert.Equal(VerificationStatuses.Rejected, dto.VerificationStatus);
        Assert.Equal(adminId, dto.VerifiedBy);
        Assert.Equal("Address does not match map pin.", dto.RejectionReason);
    }

    [Fact]
    public async Task GetSummary_ReturnsAccurateCounts()
    {
        await using var db = CreateInMemoryDb();
        await SeedListingAsync(db, VerificationStatuses.Pending);
        await SeedListingAsync(db, VerificationStatuses.Pending);
        await SeedListingAsync(db, VerificationStatuses.Verified);
        await SeedListingAsync(db, VerificationStatuses.Rejected);

        var controller = CreateController(db, Guid.NewGuid());
        var result = Assert.IsType<OkObjectResult>(await controller.GetSummary(CancellationToken.None));
        var summary = Assert.IsType<AdminHostSummaryResponse>(result.Value);

        Assert.Equal(2, summary.Pending);
        Assert.Equal(1, summary.Verified);
        Assert.Equal(1, summary.Rejected);
        Assert.Equal(4, summary.Total);
    }
}
