using System.Security.Cryptography;
using System.Text;

namespace GymManagementApi.Infrastructure;

public static class SecretsSetup
{
    private const int MinKeyLength = 32;

    /// <summary>SHA-256 of the signing key that used to be committed to the repository.</summary>
    private const string PublishedKeyFingerprint = "9789D911DBF8C1BF2BC5C6DF925A40BC86FD246D9325537B4430907C72B9D50B";

    /// <summary>
    /// Validates the signing keys. Development generates random keys for the lifetime of the process;
    /// every other environment must provide its own.
    /// </summary>
    /// <exception cref="InvalidOperationException">A key is missing, short, published or reused.</exception>
    public static void EnsureSecrets(this WebApplicationBuilder builder)
    {
        foreach (var name in new[] { "Jwt:Key", "Otp:Key" })
        {
            var value = builder.Configuration[name];
            if (string.IsNullOrWhiteSpace(value) && builder.Environment.IsDevelopment())
            {
                builder.Configuration[name] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
                continue;
            }
            if (string.IsNullOrWhiteSpace(value) || value.Length < MinKeyLength)
            {
                throw new InvalidOperationException($"{name} is missing or shorter than {MinKeyLength} characters.");
            }
            if (Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))) == PublishedKeyFingerprint)
            {
                throw new InvalidOperationException($"{name} is the key published in the repository history. Generate a new one.");
            }
        }

        if (builder.Configuration["Jwt:Key"] == builder.Configuration["Otp:Key"])
        {
            throw new InvalidOperationException("Jwt:Key and Otp:Key must differ.");
        }
    }
}
