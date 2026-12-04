namespace GymManagementApi.Services;

/// <summary>Accepts uploaded, bundled and http(s) media links. Inline base64 payloads are rejected.</summary>
public static class MediaUrlValidator
{
    public const int MaxUrlLength = 2000;

    /// <param name="url">Candidate value; empty is allowed.</param>
    /// <param name="current">Stored value: saving it unchanged is always allowed (legacy records).</param>
    public static bool IsSafeImageUrl(string? url, string? current = null)
    {
        if (string.IsNullOrWhiteSpace(url)) return true;
        var trimmed = url.Trim();
        if (current != null && trimmed == current) return true;
        if (trimmed.Length > MaxUrlLength) return false;

        if (trimmed.StartsWith("/images/", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase))
        {
            return !trimmed.Contains("..") &&
                   !trimmed.Any(c => char.IsWhiteSpace(c) || c is '"' or '\'' or '<' or '>');
        }

        return IsHttp(trimmed);
    }

    public static bool IsSafeVideoUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return true;
        var trimmed = url.Trim();
        return trimmed.Length <= MaxUrlLength && IsHttp(trimmed);
    }

    private static bool IsHttp(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) &&
        !value.Any(c => c is '"' or '<' or '>');
}
