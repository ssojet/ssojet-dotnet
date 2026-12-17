namespace SSOJet.Management;

/// <summary>Pages through a list.</summary>
public record ListOptions
{
    /// <summary>Items per page; null uses the API's default.</summary>
    public int? Limit { get; init; }

    /// <summary>The <see cref="Page{T}.NextCursor"/> of the previous page.</summary>
    public string? Cursor { get; init; }

    internal virtual Query ToQuery() => new Query().Add("limit", Limit).Add("cursor", Cursor);
}

/// <summary>One page of a list.</summary>
/// <typeparam name="T">The item type.</typeparam>
/// <param name="Data">The items of this page.</param>
/// <param name="NextCursor">Fetches the next page; null on the last page.</param>
public sealed record Page<T>(IReadOnlyList<T> Data, string? NextCursor)
{
    /// <summary>Whether another page follows.</summary>
    public bool HasMore => !string.IsNullOrEmpty(NextCursor);
}
