using System.Runtime.CompilerServices;

namespace SSOJet.Management;

internal static class Paginator
{
    /// <summary>
    /// Yields every item, fetching pages as needed. Stops with an exception when the API returns a
    /// cursor it already returned, which would otherwise loop forever.
    /// </summary>
    public static async IAsyncEnumerable<T> All<T>(
        string? startCursor,
        Func<string?, CancellationToken, Task<Page<T>>> fetch,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var cursor = startCursor;
        while (true)
        {
            var page = await fetch(cursor, cancellationToken).ConfigureAwait(false);
            foreach (var item in page.Data)
            {
                yield return item;
            }

            if (!page.HasMore)
            {
                yield break;
            }

            if (!seen.Add(page.NextCursor!))
            {
                throw new SSOJetException("SSOJet API returned the same cursor twice; stopping the iteration.");
            }

            cursor = page.NextCursor;
        }
    }
}
