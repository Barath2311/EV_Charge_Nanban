namespace ChargeNanban.Api.Configuration;

public class JwtOptions
{
    public const string SectionName = "Jwt";
    public const string DefaultCookieName = "cn_access_token";

    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public int ExpiryMinutes { get; set; } = 60;
    public string CookieName { get; set; } = DefaultCookieName;
}
