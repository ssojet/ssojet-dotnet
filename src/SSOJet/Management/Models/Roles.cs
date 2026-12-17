using System.Text.Json.Serialization;

namespace SSOJet.Management;

/// <summary>A named set of permissions.</summary>
public sealed record Role
{
    /// <summary>The role ID.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>The role name.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>The description.</summary>
    public string? Description { get; init; }

    /// <summary>Whether the role is active.</summary>
    public bool IsActive { get; init; }

    /// <summary>The permissions the role grants.</summary>
    public IReadOnlyList<string>? PermissionIds { get; init; }

    /// <summary>When the role was created.</summary>
    [JsonConverter(typeof(LenientDateTimeOffsetConverter))]
    public DateTimeOffset? CreatedAt { get; init; }

    /// <summary>When the role last changed.</summary>
    [JsonConverter(typeof(LenientDateTimeOffsetConverter))]
    public DateTimeOffset? ModifiedAt { get; init; }
}

/// <summary>The fields of a new role.</summary>
public sealed record CreateRoleRequest
{
    /// <summary>The role name. Required.</summary>
    public required string Name { get; init; }

    /// <summary>The description.</summary>
    public string? Description { get; init; }

    /// <summary>Whether the role is active. Default true.</summary>
    public bool IsActive { get; init; } = true;

    /// <summary>The permissions the role grants.</summary>
    public IReadOnlyList<string>? PermissionIds { get; init; }
}

/// <summary>Changes a role; null fields are left unchanged.</summary>
public sealed record UpdateRoleRequest
{
    /// <summary>The role name.</summary>
    public string? Name { get; init; }

    /// <summary>The description.</summary>
    public string? Description { get; init; }

    /// <summary>Whether the role is active.</summary>
    public bool? IsActive { get; init; }

    /// <summary>The permissions the role grants.</summary>
    public IReadOnlyList<string>? PermissionIds { get; init; }
}

/// <summary>A named capability that roles grant.</summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1711", Justification = "Permission is the SSOJet domain term.")]
public sealed record Permission
{
    /// <summary>The permission ID.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>The permission name.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>The description.</summary>
    public string? Description { get; init; }

    /// <summary>Whether the permission is active.</summary>
    public bool IsActive { get; init; }

    /// <summary>When the permission was created.</summary>
    [JsonConverter(typeof(LenientDateTimeOffsetConverter))]
    public DateTimeOffset? CreatedAt { get; init; }

    /// <summary>When the permission last changed.</summary>
    [JsonConverter(typeof(LenientDateTimeOffsetConverter))]
    public DateTimeOffset? ModifiedAt { get; init; }
}

/// <summary>The fields of a new permission.</summary>
public sealed record CreatePermissionRequest
{
    /// <summary>The permission name. Required.</summary>
    public required string Name { get; init; }

    /// <summary>The description.</summary>
    public string? Description { get; init; }

    /// <summary>Whether the permission is active. Default true.</summary>
    public bool IsActive { get; init; } = true;

    /// <summary>Whether the permission is granted by default.</summary>
    public bool IsDefault { get; init; }
}

/// <summary>Changes a permission; null fields are left unchanged.</summary>
public sealed record UpdatePermissionRequest
{
    /// <summary>The permission name.</summary>
    public string? Name { get; init; }

    /// <summary>The description.</summary>
    public string? Description { get; init; }

    /// <summary>Whether the permission is active.</summary>
    public bool? IsActive { get; init; }
}
