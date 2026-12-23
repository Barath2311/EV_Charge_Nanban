using ChargeNanban.Api.Entities;

namespace ChargeNanban.Api.Services;

/// <summary>
/// Evaluates host availability in the listing's local timezone (default: Asia/Kolkata).
/// Correctly handles 24-hour hosts and overnight schedules (e.g., 22:00 to 06:00).
/// </summary>
public static class AvailabilityHelper
{
    public static bool IsOpenAt(HostListing listing, DateTimeOffset utcTime)
    {
        if (listing.Is24Hours)
        {
            return true;
        }

        if (listing.OpenTime is null || listing.CloseTime is null)
        {
            return false;
        }

        var localTime = ToLocalTimeOnly(utcTime, listing.Timezone);
        var open = listing.OpenTime.Value;
        var close = listing.CloseTime.Value;

        if (open < close)
        {
            // Normal daytime schedule: e.g., 08:00 - 22:00
            return localTime >= open && localTime < close;
        }

        // Overnight schedule: e.g., 22:00 - 06:00
        return localTime >= open || localTime < close;
    }

    public static bool IsWindowWithinHours(
        HostListing listing,
        DateTimeOffset startUtc,
        DateTimeOffset endUtc)
    {
        if (endUtc <= startUtc)
        {
            return false;
        }

        if (listing.Is24Hours)
        {
            return true;
        }

        // Sample start, midpoint, and just before end; for multi-day or long bookings verify every 15 min.
        var duration = endUtc - startUtc;
        if (duration > TimeSpan.FromHours(24))
        {
            return false;
        }

        var tz = ResolveTimezone(listing.Timezone);
        for (var cursor = startUtc; cursor < endUtc; cursor = cursor.AddMinutes(15))
        {
            var local = TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(cursor, tz).DateTime);
            if (!IsLocalTimeInRange(local, listing.OpenTime, listing.CloseTime))
            {
                return false;
            }
        }

        var lastMoment = TimeOnly.FromDateTime(
            TimeZoneInfo.ConvertTime(endUtc.AddSeconds(-1), tz).DateTime);
        return IsLocalTimeInRange(lastMoment, listing.OpenTime, listing.CloseTime);
    }

    private static bool IsLocalTimeInRange(TimeOnly local, TimeOnly? open, TimeOnly? close)
    {
        if (open is null || close is null)
        {
            return false;
        }

        return open.Value < close.Value
            ? local >= open.Value && local < close.Value
            : local >= open.Value || local < close.Value;
    }

    private static TimeOnly ToLocalTimeOnly(DateTimeOffset utcTime, string timezoneId)
    {
        var tz = ResolveTimezone(timezoneId);
        return TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(utcTime, tz).DateTime);
    }

    public static TimeZoneInfo ResolveTimezone(string timezoneId)
    {
        var id = string.IsNullOrWhiteSpace(timezoneId) ? "Asia/Kolkata" : timezoneId.Trim();
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (TimeZoneNotFoundException)
        {
            // Fallback for Windows systems where older TZ data may only know "India Standard Time".
            if (id.Equals("Asia/Kolkata", StringComparison.OrdinalIgnoreCase))
            {
                return TimeZoneInfo.FindSystemTimeZoneById("India Standard Time");
            }

            return TimeZoneInfo.Utc;
        }
    }
}
