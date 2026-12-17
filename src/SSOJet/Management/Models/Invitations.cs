using System.Text.Json.Serialization;

namespace SSOJet.Management;

/// <summary>An invitee or inviter.</summary>
public sealed record Person
{
    /// <summary>The email address. Required.</summary>
    public required string Email { get; init; }

    /// <summary>The first name.</summary>
    public string? FirstName { get; init; }

    /// <summary>The last name.</summary>
    public string? LastName { get; init; }
}

/// <summary>Describes an invitation to a tenant.</summary>
public sealed record InviteRequest
{
    /// <summary>The person invited. Required.</summary>
    public required Person Invitee { get; init; }

    /// <summary>The person inviting, shown in the email. Required.</summary>
    public required Person Inviter { get; init; }

    /// <summary>At least one role. Required.</summary>
    public required IReadOnlyList<string> RoleIds { get; init; }

    /// <summary>How long the invitation is valid; SSOJet's default is 7 days.</summary>
    public TimeSpan? ExpiresIn { get; init; }

    /// <summary>Skips SSOJet's invitation email: deliver <see cref="CreatedInvitation.Url"/> yourself.</summary>
    public bool SuppressEmail { get; init; }
}

/// <summary>A pending invitation.</summary>
public sealed record Invitation
{
    /// <summary>The invitation ID.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>The invitee's email address.</summary>
    public string Email { get; init; } = string.Empty;

    /// <summary>The status.</summary>
    public string? Status { get; init; }

    /// <summary>The roles granted on acceptance.</summary>
    public IReadOnlyList<RoleRef>? Roles { get; init; }

    /// <summary>When the invitation was created.</summary>
    [JsonConverter(typeof(LenientDateTimeOffsetConverter))]
    public DateTimeOffset? CreatedAt { get; init; }

    /// <summary>When the invitation last changed.</summary>
    [JsonConverter(typeof(LenientDateTimeOffsetConverter))]
    public DateTimeOffset? ModifiedAt { get; init; }
}

/// <summary>A new or re-sent invitation.</summary>
public sealed record CreatedInvitation
{
    /// <summary>The invitation ID.</summary>
    [JsonPropertyName("invitation_id")]
    public string Id { get; init; } = string.Empty;

    /// <summary>The tenant ID.</summary>
    public string? TenantId { get; init; }

    /// <summary>The person invited.</summary>
    public Person? Invitee { get; init; }

    /// <summary>The person inviting.</summary>
    public Person? Inviter { get; init; }

    /// <summary>The roles granted on acceptance.</summary>
    public IReadOnlyList<string>? RoleIds { get; init; }

    /// <summary>When the invitation expires.</summary>
    [JsonConverter(typeof(LenientDateTimeOffsetConverter))]
    public DateTimeOffset? ExpiresAt { get; init; }

    /// <summary>Whether SSOJet sent the email.</summary>
    [JsonPropertyName("send_invitation_email")]
    public bool EmailSent { get; init; }

    /// <summary>
    /// The accept link, including its secret: anyone holding it can join the tenant. Do not log it
    /// or send it anywhere but to the invitee.
    /// </summary>
    [JsonPropertyName("invitation_url")]
    public string? Url { get; init; }

    /// <summary>Redacts <see cref="Url"/>.</summary>
    public override string ToString() => $"CreatedInvitation {{ Id = {Id}, TenantId = {TenantId}, EmailSent = {EmailSent} }}";
}

/// <summary>The result of accepting an invitation.</summary>
public sealed record AcceptedInvitation
{
    /// <summary>Whether the invitation was accepted.</summary>
    public bool Accepted { get; init; }

    /// <summary>The invitation ID.</summary>
    public string? InvitationId { get; init; }

    /// <summary>The tenant ID.</summary>
    public string? TenantId { get; init; }

    /// <summary>The tenant name.</summary>
    public string? TenantName { get; init; }

    /// <summary>The member's email address.</summary>
    public string? Email { get; init; }

    /// <summary>The member's name.</summary>
    public string? MemberName { get; init; }

    /// <summary>The membership status.</summary>
    public string? Status { get; init; }

    /// <summary>Where the member signs in.</summary>
    public string? LoginUrl { get; init; }
}

/// <summary>Filters and pages invitations.</summary>
public sealed record ListInvitationsOptions : ListOptions
{
    /// <summary>The status to list. Default <c>pending</c>.</summary>
    public string? Status { get; init; }

    internal override Query ToQuery() => base.ToQuery().Set("status", string.IsNullOrEmpty(Status) ? "pending" : Status);
}
