using System.Security.Cryptography;
using System.Text;

namespace GymManagementApi.Services;

/// <summary>
/// Cryptographic helpers used by AuthService for 6-digit OTP generation and HMAC verification.
/// </summary>
public static class OtpCryptoHelper
{
    public const int OtpExpirySeconds = 300;
    public const int OtpResendCooldownSeconds = 30;
    public const int OtpMaxAttempts = 5;

    public static byte[] ResolveHmacKey(string? configuredJwtKey) =>
        Encoding.UTF8.GetBytes(string.IsNullOrEmpty(configuredJwtKey)
            ? "GymManagementOtpFallbackSecretKey32!"
            : configuredJwtKey);

    public static string GenerateCode() =>
        RandomNumberGenerator.GetInt32(100000, 1000000).ToString("D6");

    public static string GenerateSalt() =>
        Convert.ToHexString(RandomNumberGenerator.GetBytes(16));

    public static string GenerateToken(int byteLength = 24) =>
        Convert.ToHexString(RandomNumberGenerator.GetBytes(byteLength));

    public static string ComputeHash(byte[] hmacKey, string salt, string code)
    {
        var payload = Encoding.UTF8.GetBytes($"{salt}:{code}");
        using var hmac = new HMACSHA256(hmacKey);
        return Convert.ToHexString(hmac.ComputeHash(payload));
    }

    public static bool VerifyHash(byte[] hmacKey, string salt, string code, string expectedHashHex)
    {
        if (string.IsNullOrEmpty(salt) || string.IsNullOrEmpty(expectedHashHex))
        {
            return false;
        }

        var actualBytes = Encoding.ASCII.GetBytes(ComputeHash(hmacKey, salt, code));
        var expectedBytes = Encoding.ASCII.GetBytes(expectedHashHex);
        return actualBytes.Length == expectedBytes.Length &&
               CryptographicOperations.FixedTimeEquals(actualBytes, expectedBytes);
    }
}
