using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace SSOJet.Management;

/// <summary>An organization: a customer of yours, with its own users, connections and directories.</summary>
public sealed record Tenant
{
    /// <summary>The tenant ID.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>The unique name, stored lower-cased.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>The display name.</summary>
    public string? DisplayName { get; init; }

    /// <summary>The tenant's email domains.</summary>
    public IReadOnlyList<string>? Domains { get; init; }

    /// <summary>Your ID for the tenant.</summary>
    public string? ExternalId { get; init; }

    /// <summary>Custom metadata.</summary>
    public JsonObject? Metadata { get; init; }

    /// <summary>The sign-in rules.</summary>
    public TenantRules? Rules { get; init; }

    /// <summary>The tenant's directories.</summary>
    [JsonPropertyName("directories_ids")]
    public IReadOnlyList<string>? DirectoryIds { get; init; }
}

/// <summary>A tenant's sign-in rules.</summary>
public sealed record TenantRules
{
    /// <summary>Whether profiles from outside the tenant's domains may join.</summary>
    public bool AllowProfilesOutsideTenant { get; init; }
}

/// <summary>Filters and pages the tenant list.</summary>
public sealed record ListTenantsOptions : ListOptions
{
    /// <summary>Matches <see cref="SearchField"/>, or the API's default fields.</summary>
    public string? Search { get; init; }

    /// <summary>The field <see cref="Search"/> applies to.</summary>
    public string? SearchField { get; init; }

    internal override Query ToQuery() => base.ToQuery().Add("search", Search).Add("search_field", SearchField);
}

/// <summary>The fields of a new tenant.</summary>
public sealed record CreateTenantRequest
{
    /// <summary>The unique name; SSOJet stores it lower-cased. Required.</summary>
    public required string Name { get; init; }

    /// <summary>At least one email domain, for example <c>acme.com</c>. Required.</summary>
    public required IReadOnlyList<string> Domains { get; init; }

    /// <summary>The display name.</summary>
    public string? DisplayName { get; init; }

    /// <summary>Your ID for the tenant.</summary>
    public string? ExternalId { get; init; }

    /// <summary>Custom metadata.</summary>
    public JsonObject? Metadata { get; init; }

    /// <summary>The sign-in rules.</summary>
    public TenantRules? Rules { get; init; }

    /// <summary>Users added as owners of the new tenant.</summary>
    [JsonPropertyName("user_ids")]
    public IReadOnlyList<string>? OwnerUserIds { get; init; }
}

/// <summary>Changes a tenant; null fields are left unchanged.</summary>
public sealed record UpdateTenantRequest
{
    /// <summary>The unique name.</summary>
    public string? Name { get; init; }

    /// <summary>The display name.</summary>
    public string? DisplayName { get; init; }

    /// <summary>The email domains.</summary>
    public IReadOnlyList<string>? Domains { get; init; }

    /// <summary>Your ID for the tenant.</summary>
    public string? ExternalId { get; init; }

    /// <summary>Custom metadata.</summary>
    public JsonObject? Metadata { get; init; }

    /// <summary>The sign-in rules.</summary>
    public TenantRules? Rules { get; init; }
}
