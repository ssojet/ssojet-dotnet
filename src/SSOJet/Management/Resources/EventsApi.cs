namespace SSOJet.Management;

/// <summary>Reads the event log.</summary>
public sealed class EventsApi
{
    private readonly ManagementTransport _t;

    internal EventsApi(ManagementTransport transport) => _t = transport;

    /// <summary>Returns one page of events, newest first.</summary>
    public async Task<Page<AuditEvent>> ListAsync(ListEventsOptions? options = null, CancellationToken cancellationToken = default)
    {
        var list = await _t.SendAsync(HttpMethod.Get, "/events", (options ?? new()).ToQuery(), null,
            ManagementJsonContext.Default.EventList, cancellationToken).ConfigureAwait(false);
        return new Page<AuditEvent>(list.Events ?? [], list.NextCursor);
    }

    /// <summary>Iterates over every event matching <paramref name="options"/>.</summary>
    public IAsyncEnumerable<AuditEvent> ListAllAsync(ListEventsOptions? options = null, CancellationToken cancellationToken = default)
    {
        var o = options ?? new();
        return Paginator.All(o.Cursor, (c, ct) => ListAsync(o with { Cursor = c }, ct), cancellationToken);
    }

    /// <summary>Returns an event.</summary>
    public Task<AuditEvent> GetAsync(string eventId, CancellationToken cancellationToken = default) =>
        _t.SendAsync(HttpMethod.Get, ApiPath.Of("events", ApiPath.Id(eventId, nameof(eventId))), null, null,
            ManagementJsonContext.Default.AuditEvent, cancellationToken);
}
