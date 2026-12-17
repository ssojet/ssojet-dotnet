using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace SSOJet.Management;

/// <summary>A SCIM directory connected to a tenant. Its SCIM bearer tokens are deliberately not exposed.</summary>
public sealed record ScimDirectory
{
    /// <summary>The directory ID.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>The tenant ID.</summary>
    public string TenantId { get; init; } = string.Empty;

    /// <summary>The directory name.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>The description.</summary>
    public string? Description { get; init; }

    /// <summary>The identity provider, for example <c>okta</c>.</summary>
    public string? Provider { get; init; }

    /// <summary>The directory status.</summary>
    public string? Status { get; init; }

    /// <summary>The tenant's domain.</summary>
    public string? TenantDomain { get; init; }

    /// <summary>The SCIM base URL to configure in the identity provider.</summary>
    [JsonPropertyName("scim_base_url")]
    public string? ScimBaseUrl { get; init; }

    /// <summary>The role given to provisioned users by default.</summary>
    public DirectoryRole? DefaultRole { get; init; }

    /// <summary>Directory groups mapped to roles.</summary>
    public IReadOnlyList<GroupRoleMapping>? GroupRoleMappings { get; init; }

    /// <summary>SCIM attributes mapped to profile attributes.</summary>
    public IReadOnlyList<AttributeMapping>? AttributeMappings { get; init; }

    /// <summary>The last synchronization.</summary>
    [JsonConverter(typeof(LenientDateTimeOffsetConverter))]
    public DateTimeOffset? LastSyncTime { get; init; }

    /// <summary>When the directory was created.</summary>
    [JsonConverter(typeof(LenientDateTimeOffsetConverter))]
    public DateTimeOffset? CreatedAt { get; init; }

    /// <summary>When the directory last changed.</summary>
    [JsonConverter(typeof(LenientDateTimeOffsetConverter))]
    public DateTimeOffset? UpdatedAt { get; init; }
}

/// <summary>A role assigned through a directory.</summary>
public sealed record DirectoryRole
{
    /// <summary>The mapping key.</summary>
    public string? Key { get; init; }

    /// <summary>The role ID.</summary>
    public string RoleId { get; init; } = string.Empty;

    /// <summary>The role name.</summary>
    public string? RoleName { get; init; }
}

/// <summary>Maps a directory group to a role.</summary>
public sealed record GroupRoleMapping
{
    /// <summary>The group name.</summary>
    public string GroupName { get; init; } = string.Empty;

    /// <summary>The role ID.</summary>
    public string RoleId { get; init; } = string.Empty;
}

/// <summary>Maps a SCIM attribute to a profile attribute.</summary>
public sealed record AttributeMapping
{
    /// <summary>The SCIM attribute.</summary>
    public string SourceAttribute { get; init; } = string.Empty;

    /// <summary>The profile attribute.</summary>
    public string TargetAttribute { get; init; } = string.Empty;

    /// <summary>An optional transformation.</summary>
    public string? Transformation { get; init; }
}

/// <summary>A SCIM multi-valued attribute (emails, groups, members).</summary>
public sealed record ScimMultiValued
{
    /// <summary>The value.</summary>
    [JsonPropertyName("value")]
    public string Value { get; init; } = string.Empty;

    /// <summary>The display text.</summary>
    [JsonPropertyName("display")]
    public string? Display { get; init; }

    /// <summary>The type, for example <c>work</c>.</summary>
    [JsonPropertyName("type")]
    public string? Type { get; init; }

    /// <summary>Whether this is the primary value.</summary>
    [JsonPropertyName("primary")]
    public bool Primary { get; init; }

    /// <summary>The referenced resource.</summary>
    [JsonPropertyName("$ref")]
    public string? Ref { get; init; }
}

/// <summary>A SCIM user's name.</summary>
public sealed record ScimName
{
    /// <summary>The full name.</summary>
    [JsonPropertyName("formatted")]
    public string? Formatted { get; init; }

    /// <summary>The given name.</summary>
    [JsonPropertyName("givenName")]
    public string? GivenName { get; init; }

    /// <summary>The family name.</summary>
    [JsonPropertyName("familyName")]
    public string? FamilyName { get; init; }

    /// <summary>The middle name.</summary>
    [JsonPropertyName("middleName")]
    public string? MiddleName { get; init; }
}

/// <summary>A user provisioned by a directory.</summary>
public sealed record DirectoryUser
{
    /// <summary>The directory user ID.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>The directory ID.</summary>
    public string DirectoryId { get; init; } = string.Empty;

    /// <summary>The identity provider's ID for the user.</summary>
    [JsonPropertyName("externalId")]
    public string? ExternalId { get; init; }

    /// <summary>The SCIM user name.</summary>
    [JsonPropertyName("userName")]
    public string UserName { get; init; } = string.Empty;

    /// <summary>The display name.</summary>
    [JsonPropertyName("displayName")]
    public string? DisplayName { get; init; }

    /// <summary>The name.</summary>
    public ScimName? Name { get; init; }

    /// <summary>The job title.</summary>
    public string? Title { get; init; }

    /// <summary>Whether the user is active in the directory.</summary>
    public bool Active { get; init; }

    /// <summary>The email addresses.</summary>
    public IReadOnlyList<ScimMultiValued>? Emails { get; init; }

    /// <summary>The phone numbers.</summary>
    [JsonPropertyName("phoneNumbers")]
    public IReadOnlyList<ScimMultiValued>? PhoneNumbers { get; init; }

    /// <summary>The groups.</summary>
    public IReadOnlyList<ScimMultiValued>? Groups { get; init; }

    /// <summary>The roles assigned through the directory.</summary>
    public IReadOnlyList<DirectoryRole>? Roles { get; init; }

    /// <summary>The locale.</summary>
    public string? Locale { get; init; }

    /// <summary>The time zone.</summary>
    public string? Timezone { get; init; }

    /// <summary>The user type.</summary>
    [JsonPropertyName("userType")]
    public string? UserType { get; init; }

    /// <summary>The attributes as the identity provider sent them.</summary>
    public JsonObject? RawAttributes { get; init; }
}

/// <summary>A group provisioned by a directory.</summary>
public sealed record DirectoryGroup
{
    /// <summary>The group ID.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>The directory ID.</summary>
    public string DirectoryId { get; init; } = string.Empty;

    /// <summary>The tenant ID.</summary>
    public string? TenantId { get; init; }

    /// <summary>The identity provider's ID for the group.</summary>
    [JsonPropertyName("externalId")]
    public string? ExternalId { get; init; }

    /// <summary>The display name.</summary>
    [JsonPropertyName("displayName")]
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>The members.</summary>
    public IReadOnlyList<ScimMultiValued>? Members { get; init; }

    /// <summary>The attributes as the identity provider sent them.</summary>
    public JsonObject? RawAttributes { get; init; }
}
