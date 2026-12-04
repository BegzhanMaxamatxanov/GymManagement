using System.Security.Cryptography;
using System.Text;

namespace GymManagementApi.Services;

/// <summary>Cryptographic helpers for six-digit e-mail codes.</summary>
public static class OtpCryptoHelper
{
    public const int OtpExpirySeconds = 300;
    public const int OtpResendCooldownSeconds = 30;
    public const int OtpMaxAttempts = 5;
    public const int MaxCodesPerHour = 8;

    public static byte[] ResolveHmacKey(string? configuredKey) =>
        configuredKey is { Length: >= 32 }
            ? Encoding.UTF8.GetBytes(configuredKey)
            : throw new InvalidOperationException("Otp:Key configuration is missing or shorter than 32 characters.");

    public static string GenerateCode() => RandomNumberGenerator.GetInt32(100000, 1000000).ToString("D6");

    public static string GenerateSalt() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16));

    public static string GenerateToken(int byteLength = 24) => Convert.ToHexString(RandomNumberGenerator.GetBytes(byteLength));

    public static string ComputeHash(byte[] hmacKey, string salt, string code) =>
        Convert.ToHexString(HMACSHA256.HashData(hmacKey, Encoding.UTF8.GetBytes($"{salt}:{code}")));

    public static bool VerifyHash(byte[] hmacKey, string salt, string code, string expectedHashHex) =>
        CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(ComputeHash(hmacKey, salt, code)),
            Encoding.ASCII.GetBytes(expectedHashHex));
}
