namespace SSOJet.Management;

/// <summary>Manages permissions.</summary>
public sealed class PermissionsApi
{
    private readonly ManagementTransport _t;

    internal PermissionsApi(ManagementTransport transport) => _t = transport;

    /// <summary>Returns one page of permissions.</summary>
    public async Task<Page<Permission>> ListAsync(ListOptions? options = null, CancellationToken cancellationToken = default)
    {
        var list = await _t.SendAsync(HttpMethod.Get, "/permissions", (options ?? new()).ToQuery(), null,
            ManagementJsonContext.Default.PermissionList, cancellationToken).ConfigureAwait(false);
        return new Page<Permission>(list.Permissions ?? [], list.NextCursor);
    }

    /// <summary>Iterates over every permission.</summary>
    public IAsyncEnumerable<Permission> ListAllAsync(ListOptions? options = null, CancellationToken cancellationToken = default)
    {
        var o = options ?? new();
        return Paginator.All(o.Cursor, (c, ct) => ListAsync(o with { Cursor = c }, ct), cancellationToken);
    }

    /// <summary>Returns a permission.</summary>
    public Task<Permission> GetAsync(string permissionId, CancellationToken cancellationToken = default) =>
        _t.SendAsync(HttpMethod.Get, ApiPath.Of("permissions", ApiPath.Id(permissionId, nameof(permissionId))), null, null,
            ManagementJsonContext.Default.Permission, cancellationToken);

    /// <summary>Creates a permission.</summary>
    public Task<Permission> CreateAsync(CreatePermissionRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return _t.SendAsync(HttpMethod.Post, "/permissions", null,
            ManagementTransport.Serialize(request, ManagementJsonContext.Default.CreatePermissionRequest),
            ManagementJsonContext.Default.Permission, cancellationToken);
    }

    /// <summary>Changes a permission.</summary>
    public Task<Permission> UpdateAsync(string permissionId, UpdatePermissionRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return _t.SendAsync(HttpMethod.Put, ApiPath.Of("permissions", ApiPath.Id(permissionId, nameof(permissionId))), null,
            ManagementTransport.Serialize(request, ManagementJsonContext.Default.UpdatePermissionRequest),
            ManagementJsonContext.Default.Permission, cancellationToken);
    }

    /// <summary>Deletes a permission.</summary>
    public Task DeleteAsync(string permissionId, CancellationToken cancellationToken = default) =>
        _t.SendAsync(HttpMethod.Delete, ApiPath.Of("permissions", ApiPath.Id(permissionId, nameof(permissionId))), null, null, cancellationToken);
}
