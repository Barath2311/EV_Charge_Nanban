namespace ChargeNanban.Api.Configuration;

public class OtpOptions
{
    public const string SectionName = "Otp";

    public string HmacSecret { get; set; } = string.Empty;
    public int OpenMinutesBeforeStart { get; set; } = 15;
    public int MaxAttempts { get; set; } = 5;
}
