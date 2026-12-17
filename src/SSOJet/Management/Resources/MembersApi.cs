namespace SSOJet.Management;

/// <summary>Manages the members of tenants.</summary>
public sealed class MembersApi
{
    private readonly ManagementTransport _t;

    internal MembersApi(ManagementTransport transport) => _t = transport;

    /// <summary>Returns one page of a tenant's members, with their roles (see <see cref="User.Membership"/>).</summary>
    public async Task<Page<User>> ListAsync(string tenantId, ListOptions? options = null, CancellationToken cancellationToken = default)
    {
        var path = ApiPath.Of("tenants", ApiPath.Id(tenantId, nameof(tenantId)), "users", "list");
        var list = await _t.SendAsync(HttpMethod.Get, path, (options ?? new()).ToQuery(), null,
            ManagementJsonContext.Default.UserList, cancellationToken).ConfigureAwait(false);
        return new Page<User>(list.Users ?? [], list.NextCursor);
    }

    /// <summary>Iterates over every member of a tenant.</summary>
    public IAsyncEnumerable<User> ListAllAsync(string tenantId, ListOptions? options = null, CancellationToken cancellationToken = default)
    {
        _ = ApiPath.Id(tenantId, nameof(tenantId));
        var o = options ?? new();
        return Paginator.All(o.Cursor, (c, ct) => ListAsync(tenantId, o with { Cursor = c }, ct), cancellationToken);
    }

    /// <summary>Adds existing users to a tenant as active members, with no roles.</summary>
    public Task AddAsync(string tenantId, IReadOnlyList<string> userIds, CancellationToken cancellationToken = default) =>
        _t.SendAsync(HttpMethod.Post, ApiPath.Of("tenants", ApiPath.Id(tenantId, nameof(tenantId)), "users"), null,
            UserIds(userIds), cancellationToken);

    /// <summary>
    /// Removes members from a tenant. SSOJet refuses to remove a tenant's last owner: the
    /// <see cref="SSOJetConflictException"/> then has <see cref="SSOJetApiException.Error"/> <c>last_owner</c>.
    /// </summary>
    public Task RemoveAsync(string tenantId, IReadOnlyList<string> userIds, CancellationToken cancellationToken = default) =>
        _t.SendAsync(HttpMethod.Delete, ApiPath.Of("tenants", ApiPath.Id(tenantId, nameof(tenantId)), "users"), null,
            UserIds(userIds), cancellationToken);

    /// <summary>Returns a member's roles in a tenant.</summary>
    public async Task<IReadOnlyList<Role>> ListRolesAsync(string tenantId, string userId, CancellationToken cancellationToken = default)
    {
        var path = ApiPath.Of("tenants", ApiPath.Id(tenantId, nameof(tenantId)), "users", ApiPath.Id(userId, nameof(userId)), "roles");
        var list = await _t.SendAsync(HttpMethod.Get, path, null, null, ManagementJsonContext.Default.RoleList, cancellationToken)
            .ConfigureAwait(false);
        return list.Roles ?? [];
    }

    /// <summary>Sets a member's roles in a tenant.</summary>
    public Task AssignRolesAsync(string tenantId, string userId, IReadOnlyList<string> roleIds, CancellationToken cancellationToken = default)
    {
        var path = ApiPath.Of("tenants", ApiPath.Id(tenantId, nameof(tenantId)), "users", ApiPath.Id(userId, nameof(userId)), "roles");
        var body = new AssignRolesBody(tenantId, roleIds ?? []);
        return _t.SendAsync(HttpMethod.Post, path, null,
            ManagementTransport.Serialize(body, ManagementJsonContext.Default.AssignRolesBody), cancellationToken);
    }

    private static byte[] UserIds(IReadOnlyList<string> userIds)
    {
        if (userIds is not { Count: > 0 })
        {
            throw new ArgumentException("SSOJet: at least one user ID is required.", nameof(userIds));
        }

        foreach (var id in userIds)
        {
            _ = ApiPath.Id(id, nameof(userIds));
        }

        return ManagementTransport.Serialize(new UserIdsBody(userIds), ManagementJsonContext.Default.UserIdsBody);
    }
}
