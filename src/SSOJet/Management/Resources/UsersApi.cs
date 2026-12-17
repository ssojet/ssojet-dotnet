namespace SSOJet.Management;

/// <summary>Manages users.</summary>
public sealed class UsersApi
{
    private readonly ManagementTransport _t;

    internal UsersApi(ManagementTransport transport) => _t = transport;

    /// <summary>Returns one page of users.</summary>
    public async Task<Page<User>> ListAsync(ListUsersOptions? options = null, CancellationToken cancellationToken = default)
    {
        var list = await _t.SendAsync(HttpMethod.Get, "/users", (options ?? new()).ToQuery(), null,
            ManagementJsonContext.Default.UserList, cancellationToken).ConfigureAwait(false);
        return new Page<User>(list.Users ?? [], list.NextCursor);
    }

    /// <summary>Iterates over every user matching <paramref name="options"/>, fetching pages as needed.</summary>
    public IAsyncEnumerable<User> ListAllAsync(ListUsersOptions? options = null, CancellationToken cancellationToken = default)
    {
        var o = options ?? new();
        return Paginator.All(o.Cursor, (c, ct) => ListAsync(o with { Cursor = c }, ct), cancellationToken);
    }

    /// <summary>Returns a user.</summary>
    public Task<User> GetAsync(string userId, CancellationToken cancellationToken = default) =>
        _t.SendAsync(HttpMethod.Get, ApiPath.Of("users", ApiPath.Id(userId, nameof(userId))), null, null,
            ManagementJsonContext.Default.User, cancellationToken);

    /// <summary>Creates a user.</summary>
    public Task<User> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Email, nameof(request));
        return _t.SendAsync(HttpMethod.Post, "/users", null,
            ManagementTransport.Serialize(request, ManagementJsonContext.Default.CreateUserRequest),
            ManagementJsonContext.Default.User, cancellationToken);
    }

    /// <summary>Changes a user.</summary>
    public Task<User> UpdateAsync(string userId, UpdateUserRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return _t.SendAsync(HttpMethod.Put, ApiPath.Of("users", ApiPath.Id(userId, nameof(userId))), null,
            ManagementTransport.Serialize(request, ManagementJsonContext.Default.UpdateUserRequest),
            ManagementJsonContext.Default.User, cancellationToken);
    }

    /// <summary>Deletes a user.</summary>
    public Task DeleteAsync(string userId, CancellationToken cancellationToken = default) =>
        _t.SendAsync(HttpMethod.Delete, ApiPath.Of("users", ApiPath.Id(userId, nameof(userId))), null, null, cancellationToken);

    /// <summary>Lists the tenants a user belongs to, with the user's roles.</summary>
    public Task<IReadOnlyList<UserTenant>> ListTenantsAsync(string userId, CancellationToken cancellationToken = default) =>
        TenantListAsync(userId, "tenants", cancellationToken);

    /// <summary>Lists a user's roles, grouped by tenant.</summary>
    public Task<IReadOnlyList<UserTenant>> ListRolesAsync(string userId, CancellationToken cancellationToken = default) =>
        TenantListAsync(userId, "roles", cancellationToken);

    /// <summary>Lists a user's permissions, grouped by tenant and role (see <see cref="RoleRef.Permissions"/>).</summary>
    public Task<IReadOnlyList<UserTenant>> ListPermissionsAsync(string userId, CancellationToken cancellationToken = default) =>
        TenantListAsync(userId, "permissions", cancellationToken);

    /// <summary>Sets the user's roles in a tenant.</summary>
    public Task<User> AssignRolesAsync(string userId, string tenantId, IReadOnlyList<string> roleIds, CancellationToken cancellationToken = default)
    {
        var path = ApiPath.Of("users", ApiPath.Id(userId, nameof(userId)), "roles");
        var body = new AssignRolesBody(ApiPath.Id(tenantId, nameof(tenantId)), roleIds ?? []);
        return _t.SendAsync(HttpMethod.Put, path, null,
            ManagementTransport.Serialize(body, ManagementJsonContext.Default.AssignRolesBody),
            ManagementJsonContext.Default.User, cancellationToken);
    }

    private async Task<IReadOnlyList<UserTenant>> TenantListAsync(string userId, string sub, CancellationToken cancellationToken)
    {
        var list = await _t.SendAsync(HttpMethod.Get, ApiPath.Of("users", ApiPath.Id(userId, nameof(userId)), sub), null, null,
            ManagementJsonContext.Default.UserTenantList, cancellationToken).ConfigureAwait(false);
        return list.Tenants ?? [];
    }
}
