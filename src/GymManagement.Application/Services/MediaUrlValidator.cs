using System.Text.RegularExpressions;

namespace GymManagementApi.Services;

public static partial class MediaUrlValidator
{
    public const int MaxDataImageLength = 2_800_000;

    [GeneratedRegex(@"^data:image/(jpeg|jpg|png|webp|gif);base64,[A-Za-z0-9+/=]+$", RegexOptions.IgnoreCase)]
    private static partial Regex SafeDataImageRegex();

    public static bool IsSafeImageUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return true;
        }

        var trimmed = url.Trim();

        if (trimmed.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed.Length <= MaxDataImageLength && SafeDataImageRegex().IsMatch(trimmed);
        }

        if (trimmed.StartsWith("/images/", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase))
        {
            return !trimmed.Contains("..") &&
                   !trimmed.Any(c => char.IsWhiteSpace(c) || c == '"' || c == '\'' || c == '<' || c == '>');
        }

        return Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) &&
               (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }

    public static bool IsSafeVideoUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return true;
        }

        var trimmed = url.Trim();
        return Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) &&
               (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }
}
