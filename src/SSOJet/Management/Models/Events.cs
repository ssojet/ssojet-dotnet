using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace SSOJet.Management;

/// <summary>An entry of the event log.</summary>
public sealed record AuditEvent
{
    /// <summary>The event ID.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>The event name, for example <c>user.created</c>.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>The session the event belongs to.</summary>
    public string? SessionId { get; init; }

    /// <summary>A human-readable summary.</summary>
    public string? Summary { get; init; }

    /// <summary>The event's data.</summary>
    public JsonObject? Data { get; init; }

    /// <summary>Where the event came from.</summary>
    public EventContext? Context { get; init; }

    /// <summary>When the event happened.</summary>
    [JsonConverter(typeof(LenientDateTimeOffsetConverter))]
    public DateTimeOffset? CreatedAt { get; init; }

    /// <summary>When the entry last changed.</summary>
    [JsonConverter(typeof(LenientDateTimeOffsetConverter))]
    public DateTimeOffset? UpdatedAt { get; init; }
}

/// <summary>Where an event came from.</summary>
public sealed record EventContext
{
    /// <summary>The client ID.</summary>
    public string? ClientId { get; init; }

    /// <summary>The IP address.</summary>
    public string? IpAddress { get; init; }

    /// <summary>The user agent.</summary>
    public string? UserAgent { get; init; }

    /// <summary>The country.</summary>
    public string? Country { get; init; }

    /// <summary>The city.</summary>
    public string? City { get; init; }
}

/// <summary>Filters and pages the event log.</summary>
public sealed record ListEventsOptions : ListOptions
{
    /// <summary>Keeps only these events, for example <c>user.created</c>.</summary>
    public IReadOnlyList<string>? Names { get; init; }

    /// <summary>Keeps events of this tenant.</summary>
    public string? TenantId { get; init; }

    /// <summary>Keeps events of this user.</summary>
    public string? UserId { get; init; }

    /// <summary>Keeps events with this status.</summary>
    public string? Status { get; init; }

    /// <summary>Keeps events for this email address.</summary>
    public string? Email { get; init; }

    /// <summary>Keeps events of this session.</summary>
    public string? SessionId { get; init; }

    /// <summary>Free-text search.</summary>
    public string? Search { get; init; }

    /// <summary>Lower bound of the creation time.</summary>
    public DateTimeOffset? From { get; init; }

    /// <summary>Upper bound of the creation time.</summary>
    public DateTimeOffset? To { get; init; }

    internal override Query ToQuery()
    {
        var q = base.ToQuery();
        foreach (var name in Names ?? [])
        {
            q.Add("event", name);
        }

        return q.Add("tenant_id", TenantId).Add("user_id", UserId).Add("status", Status).Add("email", Email)
            .Add("session_id", SessionId).Add("search", Search).Add("from", From).Add("to", To);
    }
}
