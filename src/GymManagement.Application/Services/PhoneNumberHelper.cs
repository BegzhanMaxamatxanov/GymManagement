using System.Text;
using System.Text.RegularExpressions;

namespace GymManagementApi.Services;

public static partial class PhoneNumberHelper
{
    [GeneratedRegex(@"^\+[1-9]\d{9,14}$")]
    private static partial Regex E164Regex();

    public static bool TryNormalize(string? raw, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var sb = new StringBuilder();
        var trimmed = raw.Trim();
        for (int i = 0; i < trimmed.Length; i++)
        {
            var c = trimmed[i];
            if (char.IsDigit(c))
            {
                sb.Append(c);
            }
            else if (c == '+' && sb.Length == 0)
            {
                sb.Append(c);
            }
            else if (c is ' ' or '-' or '(' or ')' or '.')
            {
                continue;
            }
            else
            {
                return false;
            }
        }

        var cleaned = sb.ToString();
        if (!cleaned.StartsWith('+'))
        {
            if (cleaned.Length == 11 && cleaned.StartsWith('8'))
            {
                cleaned = "+7" + cleaned[1..];
            }
            else if (cleaned.Length == 11 && cleaned.StartsWith('7'))
            {
                cleaned = "+" + cleaned;
            }
            else if (cleaned.Length == 10 && cleaned.StartsWith('7'))
            {
                cleaned = "+7" + cleaned;
            }
            else if (cleaned.Length == 9)
            {
                // Local Uzbekistan mobile numbers (e.g. 90 123 45 67 or 88 007 87 70)
                cleaned = "+998" + cleaned;
            }
            else
            {
                cleaned = "+" + cleaned;
            }
        }

        if (!E164Regex().IsMatch(cleaned))
        {
            return false;
        }

        normalized = cleaned;
        return true;
    }

    public static string MaskEmail(string email)
    {
        var trimmed = (email ?? string.Empty).Trim();
        var atIndex = trimmed.IndexOf('@');
        if (atIndex <= 1 || atIndex >= trimmed.Length - 1)
        {
            return "•••@•••";
        }

        var local = trimmed[..atIndex];
        var domain = trimmed[(atIndex + 1)..];
        var visible = local.Length switch
        {
            <= 2 => local[..1] + "***",
            _ => local[..2] + "***" + local[^1..]
        };

        return $"{visible}@{domain}";
    }
}
