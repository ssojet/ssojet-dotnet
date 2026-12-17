using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace SSOJet.Management;

/// <summary>An SSOJet user profile.</summary>
public sealed record User
{
    /// <summary>The user ID.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>The email address.</summary>
    public string Email { get; init; } = string.Empty;

    /// <summary>The first name.</summary>
    public string? FirstName { get; init; }

    /// <summary>The last name.</summary>
    public string? LastName { get; init; }

    /// <summary>The phone number.</summary>
    public string? Phone { get; init; }

    /// <summary>The avatar URL.</summary>
    public string? AvatarUrl { get; init; }

    /// <summary>Whether the user may sign in.</summary>
    public bool IsActive { get; init; }

    /// <summary>How the user was created.</summary>
    public string? Source { get; init; }

    /// <summary>Custom metadata.</summary>
    [JsonPropertyName("user_metadata")]
    public JsonObject? Metadata { get; init; }

    /// <summary>The ways the user signs in.</summary>
    public IReadOnlyList<Identity>? Identities { get; init; }

    /// <summary>The user's tenant memberships, when listed.</summary>
    public IReadOnlyList<UserMembership>? Tenants { get; init; }

    /// <summary>The last sign-in.</summary>
    [JsonConverter(typeof(LenientDateTimeOffsetConverter))]
    public DateTimeOffset? LastLoginAt { get; init; }

    /// <summary>When the user was created.</summary>
    [JsonConverter(typeof(LenientDateTimeOffsetConverter))]
    public DateTimeOffset? CreatedAt { get; init; }

    /// <summary>When the user last changed.</summary>
    [JsonConverter(typeof(LenientDateTimeOffsetConverter))]
    public DateTimeOffset? ModifiedAt { get; init; }

    /// <summary>Returns the user's membership of a tenant, when listed.</summary>
    public UserMembership? Membership(string tenantId) => Tenants?.FirstOrDefault(m => m.TenantId == tenantId);
}

/// <summary>A way a user signs in: a connection or provider.</summary>
public sealed record Identity
{
    /// <summary>The identity ID.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>The provider.</summary>
    public string Provider { get; init; } = string.Empty;

    /// <summary>The first name from the provider.</summary>
    public string? FirstName { get; init; }

    /// <summary>The last name from the provider.</summary>
    public string? LastName { get; init; }

    /// <summary>When the identity was linked.</summary>
    [JsonConverter(typeof(LenientDateTimeOffsetConverter))]
    public DateTimeOffset? CreatedAt { get; init; }

    /// <summary>When the identity last changed.</summary>
    [JsonConverter(typeof(LenientDateTimeOffsetConverter))]
    public DateTimeOffset? ModifiedAt { get; init; }
}

/// <summary>A user's membership of one tenant.</summary>
public sealed record UserMembership
{
    /// <summary>The tenant ID.</summary>
    public string TenantId { get; init; } = string.Empty;

    /// <summary>The tenant name.</summary>
    public string? TenantName { get; init; }

    /// <summary><c>active</c>, or <c>pending</c> for an invitation not yet accepted.</summary>
    public string? Status { get; init; }

    /// <summary>The roles held in the tenant.</summary>
    public IReadOnlyList<RoleRef>? Roles { get; init; }
}

/// <summary>A role held in a tenant.</summary>
public sealed record RoleRef
{
    /// <summary>The role ID.</summary>
    [JsonPropertyName("role_id")]
    public string Id { get; init; } = string.Empty;

    /// <summary>The role name.</summary>
    [JsonPropertyName("role_name")]
    public string Name { get; init; } = string.Empty;

    /// <summary>The role's permissions, when listed.</summary>
    public IReadOnlyList<string>? Permissions { get; init; }
}

/// <summary>A tenant a user belongs to, with the user's roles in it.</summary>
public sealed record UserTenant
{
    /// <summary>The tenant ID.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>The tenant name.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>The tenant's email domains.</summary>
    public IReadOnlyList<string>? Domains { get; init; }

    /// <summary>Your ID for the tenant.</summary>
    public string? ExternalId { get; init; }

    /// <summary>Whether the tenant is active.</summary>
    public bool IsActive { get; init; }

    /// <summary>The user's roles in the tenant.</summary>
    public IReadOnlyList<RoleRef>? Roles { get; init; }

    /// <summary>The tenant's sign-in rules.</summary>
    public TenantRules? Rules { get; init; }
}

/// <summary>Filters and pages the user list.</summary>
public sealed record ListUsersOptions : ListOptions
{
    /// <summary>Matches one address exactly.</summary>
    public string? Email { get; init; }

    /// <summary>Matches <see cref="SearchField"/>, or the API's default fields.</summary>
    public string? Search { get; init; }

    /// <summary>The field <see cref="Search"/> applies to.</summary>
    public string? SearchField { get; init; }

    internal override Query ToQuery() => base.ToQuery()
        .Add("email", Email).Add("search", Search).Add("search_field", SearchField);
}

/// <summary>The fields of a new user.</summary>
public sealed record CreateUserRequest
{
    /// <summary>The email address. Required.</summary>
    public required string Email { get; init; }

    /// <summary>The first name.</summary>
    public string? FirstName { get; init; }

    /// <summary>The last name.</summary>
    public string? LastName { get; init; }

    /// <summary>The phone number.</summary>
    public string? Phone { get; init; }

    /// <summary>The avatar URL.</summary>
    public string? AvatarUrl { get; init; }

    /// <summary>Whether the user may sign in. Default: SSOJet's default.</summary>
    public bool? IsActive { get; init; }

    /// <summary>Custom metadata.</summary>
    [JsonPropertyName("user_metadata")]
    public JsonObject? Metadata { get; init; }
}

/// <summary>Changes a user; null fields are left unchanged.</summary>
public sealed record UpdateUserRequest
{
    /// <summary>The email address.</summary>
    public string? Email { get; init; }

    /// <summary>The first name.</summary>
    public string? FirstName { get; init; }

    /// <summary>The last name.</summary>
    public string? LastName { get; init; }

    /// <summary>The phone number.</summary>
    public string? Phone { get; init; }

    /// <summary>The avatar URL.</summary>
    public string? AvatarUrl { get; init; }

    /// <summary>Whether the user may sign in.</summary>
    public bool? IsActive { get; init; }

    /// <summary>Custom metadata.</summary>
    [JsonPropertyName("user_metadata")]
    public JsonObject? Metadata { get; init; }
}
