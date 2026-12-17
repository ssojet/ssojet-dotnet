namespace SSOJet.AspNetCore;

/// <summary>Validates post-login and post-logout redirect targets, so they cannot send users to another site.</summary>
public static class ReturnUrl
{
    private const int MaxLength = 2048;

    /// <summary>
    /// True when <paramref name="url"/> is a same-origin relative path: it starts with a single
    /// <c>/</c>, holds no backslash or control character, and stays so after percent-decoding
    /// (which refuses <c>//evil</c>, <c>/\evil</c>, <c>/%2F%2Fevil</c> and similar).
    /// </summary>
    public static bool IsSafe(string? url)
    {
        if (string.IsNullOrEmpty(url) || url.Length > MaxLength)
        {
            return false;
        }

        var current = url;
        for (var i = 0; i < 3; i++)
        {
            if (!IsSafeLiteral(current))
            {
                return false;
            }

            string decoded;
            try
            {
                decoded = Uri.UnescapeDataString(current);
            }
            catch (UriFormatException)
            {
                return false;
            }

            if (decoded == current)
            {
                return Uri.TryCreate(url, UriKind.Relative, out _);
            }

            current = decoded;
        }

        // Still decoding after three rounds: refuse rather than guess.
        return false;
    }

    /// <summary>Returns <paramref name="url"/> when it is safe, otherwise <paramref name="fallback"/>.</summary>
    public static string OrDefault(string? url, string fallback = "/") => IsSafe(url) ? url! : fallback;

    private static bool IsSafeLiteral(string s)
    {
        if (s.Length == 0 || s[0] != '/')
        {
            return false;
        }

        if (s.Length > 1 && (s[1] == '/' || s[1] == '\\'))
        {
            return false;
        }

        foreach (var c in s)
        {
            if (c == '\\' || char.IsControl(c) || c is (char)0x2028 or (char)0x2029)
            {
                return false;
            }
        }

        return true;
    }
}
