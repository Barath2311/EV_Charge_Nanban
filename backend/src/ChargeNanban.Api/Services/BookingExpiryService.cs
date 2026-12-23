using ChargeNanban.Api.Data;
using ChargeNanban.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace ChargeNanban.Api.Services;

/// <summary>
/// Shared helper that enforces the 15-minute no-show policy.
/// Called both by the background worker and lazily before booking reads/creates so slots
/// open up immediately once the grace period passes.
/// </summary>
public static class BookingExpiryHelper
{
    public static readonly TimeSpan NoShowGracePeriod = TimeSpan.FromMinutes(15);

    public static async Task<int> ExpireOverdueBookingsAsync(
        AppDbContext dbContext,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        var cutoff = nowUtc - NoShowGracePeriod;

        var overdue = await dbContext.Bookings
            .Where(b =>
                b.Status == BookingStatuses.Confirmed &&
                b.OtpVerifiedAt == null &&
                b.StartTime <= cutoff)
            .ToListAsync(cancellationToken);

        if (overdue.Count == 0)
        {
            return 0;
        }

        foreach (var booking in overdue)
        {
            booking.Status = BookingStatuses.Expired;
            booking.UpdatedAt = nowUtc;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return overdue.Count;
    }
}

public class BookingExpiryService(
    IServiceScopeFactory scopeFactory,
    ILogger<BookingExpiryService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);

        while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                if (!await db.Database.CanConnectAsync(stoppingToken))
                {
                    continue;
                }

                var expiredCount = await BookingExpiryHelper.ExpireOverdueBookingsAsync(
                    db,
                    DateTimeOffset.UtcNow,
                    stoppingToken);

                if (expiredCount > 0)
                {
                    logger.LogInformation("Expired {Count} no-show booking(s).", expiredCount);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Booking expiry sweep failed.");
            }
        }
    }
}
