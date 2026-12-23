namespace ChargeNanban.Api.Configuration;

public class OsrmOptions
{
    public const string SectionName = "Osrm";

    public string BaseUrl { get; set; } = "https://router.project-osrm.org";
    public int TimeoutSeconds { get; set; } = 6;
    public int CacheMinutes { get; set; } = 15;
}
