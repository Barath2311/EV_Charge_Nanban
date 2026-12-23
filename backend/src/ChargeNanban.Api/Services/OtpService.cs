using System.Security.Cryptography;
using System.Text;
using ChargeNanban.Api.Configuration;
using Microsoft.Extensions.Options;

namespace ChargeNanban.Api.Services;

/// <summary>
/// Generates CSPRNG 6-digit OTPs and stores only an HMAC-SHA256 digest bound to the booking ID.
/// Uses FixedTimeEquals to resist timing attacks.
/// </summary>
public class OtpService(IOptions<OtpOptions> options)
{
    private readonly OtpOptions _options = options.Value;

    public int OpenMinutesBeforeStart => Math.Max(1, _options.OpenMinutesBeforeStart);
    public int MaxAttempts => Math.Max(1, _options.MaxAttempts);

    public string GenerateOtpCode() =>
        RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");

    public string ComputeHmac(Guid bookingId, string otpCode)
    {
        var keyBytes = Encoding.UTF8.GetBytes(_options.HmacSecret);
        var messageBytes = Encoding.UTF8.GetBytes($"{bookingId:N}:{otpCode.Trim()}");
        var mac = HMACSHA256.HashData(keyBytes, messageBytes);
        return Convert.ToHexString(mac);
    }

    public bool VerifyOtp(Guid bookingId, string providedOtp, string storedHmacHex)
    {
        if (string.IsNullOrWhiteSpace(providedOtp) || string.IsNullOrWhiteSpace(storedHmacHex))
        {
            return false;
        }

        byte[] expectedBytes;
        try
        {
            expectedBytes = Convert.FromHexString(storedHmacHex);
        }
        catch (FormatException)
        {
            return false;
        }

        var keyBytes = Encoding.UTF8.GetBytes(_options.HmacSecret);
        var messageBytes = Encoding.UTF8.GetBytes($"{bookingId:N}:{providedOtp.Trim()}");
        var actualBytes = HMACSHA256.HashData(keyBytes, messageBytes);

        return CryptographicOperations.FixedTimeEquals(actualBytes, expectedBytes);
    }
}
