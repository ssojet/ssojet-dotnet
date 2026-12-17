namespace SSOJet.Management;

internal sealed record AccessToken(string Value, TimeSpan Lifetime);

/// <summary>
/// Caches the client-credentials access token and renews it shortly before it expires. Concurrent
/// callers that need a new token share one request.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001", Justification = "SemaphoreSlim needs disposal only once AvailableWaitHandle is used, which it never is.")]
internal sealed class TokenCache(TimeProvider time)
{
    private static readonly TimeSpan s_refreshMargin = TimeSpan.FromSeconds(60);

    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly object _gate = new();
    private string? _value;
    private DateTimeOffset _refreshAt;

    /// <summary>Returns a valid token. <paramref name="refused"/>, when set, is a token the API just refused.</summary>
    public async Task<string> GetAsync(Func<CancellationToken, Task<AccessToken>> fetch, string? refused, CancellationToken cancellationToken)
    {
        if (TryGetCached(refused) is { } cached)
        {
            return cached;
        }

        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // Another caller may have renewed it while this one waited.
            if (TryGetCached(refused) is { } fresh)
            {
                return fresh;
            }

            lock (_gate)
            {
                _value = null;
            }

            var token = await fetch(cancellationToken).ConfigureAwait(false);
            var margin = token.Lifetime / 2 < s_refreshMargin ? token.Lifetime / 2 : s_refreshMargin;
            lock (_gate)
            {
                _value = token.Value;
                _refreshAt = time.GetUtcNow() + token.Lifetime - margin;
            }

            return token.Value;
        }
        finally
        {
            _lock.Release();
        }
    }

    private string? TryGetCached(string? refused)
    {
        lock (_gate)
        {
            return _value is not null && _value != refused && time.GetUtcNow() < _refreshAt ? _value : null;
        }
    }
}
