namespace SSOJet.Management;

/// <summary>Manages roles.</summary>
public sealed class RolesApi
{
    private readonly ManagementTransport _t;

    internal RolesApi(ManagementTransport transport) => _t = transport;

    /// <summary>Returns one page of roles.</summary>
    public async Task<Page<Role>> ListAsync(ListOptions? options = null, CancellationToken cancellationToken = default)
    {
        var list = await _t.SendAsync(HttpMethod.Get, "/roles", (options ?? new()).ToQuery(), null,
            ManagementJsonContext.Default.RoleList, cancellationToken).ConfigureAwait(false);
        return new Page<Role>(list.Roles ?? [], list.NextCursor);
    }

    /// <summary>Iterates over every role.</summary>
    public IAsyncEnumerable<Role> ListAllAsync(ListOptions? options = null, CancellationToken cancellationToken = default)
    {
        var o = options ?? new();
        return Paginator.All(o.Cursor, (c, ct) => ListAsync(o with { Cursor = c }, ct), cancellationToken);
    }

    /// <summary>Returns a role.</summary>
    public Task<Role> GetAsync(string roleId, CancellationToken cancellationToken = default) =>
        _t.SendAsync(HttpMethod.Get, ApiPath.Of("roles", ApiPath.Id(roleId, nameof(roleId))), null, null,
            ManagementJsonContext.Default.Role, cancellationToken);

    /// <summary>Creates a role.</summary>
    public Task<Role> CreateAsync(CreateRoleRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return _t.SendAsync(HttpMethod.Post, "/roles", null,
            ManagementTransport.Serialize(request, ManagementJsonContext.Default.CreateRoleRequest),
            ManagementJsonContext.Default.Role, cancellationToken);
    }

    /// <summary>Changes a role.</summary>
    public Task<Role> UpdateAsync(string roleId, UpdateRoleRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var body = new UpdateRoleBody(ApiPath.Id(roleId, nameof(roleId)), request.Name, request.Description, request.IsActive, request.PermissionIds);
        return _t.SendAsync(HttpMethod.Put, ApiPath.Of("roles", roleId), null,
            ManagementTransport.Serialize(body, ManagementJsonContext.Default.UpdateRoleBody),
            ManagementJsonContext.Default.Role, cancellationToken);
    }

    /// <summary>Deletes a role.</summary>
    public Task DeleteAsync(string roleId, CancellationToken cancellationToken = default) =>
        _t.SendAsync(HttpMethod.Delete, ApiPath.Of("roles", ApiPath.Id(roleId, nameof(roleId))), null, null, cancellationToken);

    /// <summary>Sets the permissions of a role.</summary>
    public Task<Role> AssignPermissionsAsync(string roleId, IReadOnlyList<string> permissionIds, CancellationToken cancellationToken = default)
    {
        var body = new AssignPermissionsBody(ApiPath.Id(roleId, nameof(roleId)), permissionIds ?? []);
        return _t.SendAsync(HttpMethod.Put, "/roles/assignpermission", null,
            ManagementTransport.Serialize(body, ManagementJsonContext.Default.AssignPermissionsBody),
            ManagementJsonContext.Default.Role, cancellationToken);
    }
}
