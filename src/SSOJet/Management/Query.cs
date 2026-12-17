using System.Globalization;
using System.Text;

namespace SSOJet.Management;

/// <summary>A query string under construction. Every name and value is percent-encoded.</summary>
internal sealed class Query
{
    private readonly List<KeyValuePair<string, string>> _items = [];

    public Query Set(string name, string? value)
    {
        _items.RemoveAll(i => i.Key == name);
        return Add(name, value);
    }

    public Query Add(string name, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            _items.Add(new(name, value));
        }

        return this;
    }

    public Query Add(string name, int? value) =>
        value is > 0 ? Add(name, value.Value.ToString(CultureInfo.InvariantCulture)) : this;

    public Query Add(string name, DateTimeOffset? value) =>
        value is { } v ? Add(name, v.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)) : this;

    public string Encode()
    {
        var b = new StringBuilder();
        foreach (var (k, v) in _items)
        {
            if (b.Length > 0)
            {
                b.Append('&');
            }

            b.Append(Uri.EscapeDataString(k)).Append('=').Append(Uri.EscapeDataString(v));
        }

        return b.ToString();
    }
}

/// <summary>Builds request paths, escaping every segment so an ID can never add a segment, query or fragment.</summary>
internal static class ApiPath
{
    public static string Of(params ReadOnlySpan<string> segments)
    {
        var b = new StringBuilder();
        foreach (var s in segments)
        {
            b.Append('/').Append(Uri.EscapeDataString(s));
        }

        return b.ToString();
    }

    /// <summary>Rejects empty IDs, and <c>.</c> / <c>..</c>, which escaping leaves unchanged and a proxy could resolve.</summary>
    public static string Id(string? value, string paramName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException($"SSOJet: {paramName} must not be empty.", paramName);
        }

        if (value.Trim() is "." or "..")
        {
            throw new ArgumentException($"SSOJet: {paramName} is not a valid ID.", paramName);
        }

        return value;
    }
}
