namespace SSOJet.Management;

/// <summary>Reads directories and what they provisioned.</summary>
public sealed class DirectoriesApi
{
    private readonly ManagementTransport _t;

    internal DirectoriesApi(ManagementTransport transport) => _t = transport;

    /// <summary>Returns one page of a tenant's directories.</summary>
    public async Task<Page<ScimDirectory>> ListAsync(string tenantId, ListOptions? options = null, CancellationToken cancellationToken = default)
    {
        var path = ApiPath.Of("tenants", ApiPath.Id(tenantId, nameof(tenantId)), "directories");
        var list = await _t.SendAsync(HttpMethod.Get, path, (options ?? new()).ToQuery(), null,
            ManagementJsonContext.Default.DirectoryList, cancellationToken).ConfigureAwait(false);
        return new Page<ScimDirectory>(list.Directories ?? [], list.NextCursor);
    }

    /// <summary>Returns a directory.</summary>
    public Task<ScimDirectory> GetAsync(string tenantId, string directoryId, CancellationToken cancellationToken = default) =>
        _t.SendAsync(HttpMethod.Get, DirectoryPath(tenantId, directoryId), null, null,
            ManagementJsonContext.Default.ScimDirectory, cancellationToken);

    /// <summary>Returns one page of a directory's users.</summary>
    public async Task<Page<DirectoryUser>> ListUsersAsync(string tenantId, string directoryId, ListOptions? options = null, CancellationToken cancellationToken = default)
    {
        var list = await _t.SendAsync(HttpMethod.Get, DirectoryPath(tenantId, directoryId) + "/users", (options ?? new()).ToQuery(), null,
            ManagementJsonContext.Default.DirectoryUserList, cancellationToken).ConfigureAwait(false);
        return new Page<DirectoryUser>(list.Users ?? [], list.NextCursor);
    }

    /// <summary>Iterates over every user of a directory.</summary>
    public IAsyncEnumerable<DirectoryUser> ListAllUsersAsync(string tenantId, string directoryId, ListOptions? options = null, CancellationToken cancellationToken = default)
    {
        _ = DirectoryPath(tenantId, directoryId);
        var o = options ?? new();
        return Paginator.All(o.Cursor, (c, ct) => ListUsersAsync(tenantId, directoryId, o with { Cursor = c }, ct), cancellationToken);
    }

    /// <summary>Returns a directory user.</summary>
    public Task<DirectoryUser> GetUserAsync(string tenantId, string directoryId, string userId, CancellationToken cancellationToken = default) =>
        _t.SendAsync(HttpMethod.Get, DirectoryPath(tenantId, directoryId) + ApiPath.Of("users", ApiPath.Id(userId, nameof(userId))), null, null,
            ManagementJsonContext.Default.DirectoryUser, cancellationToken);

    /// <summary>Returns one page of a directory's groups.</summary>
    public async Task<Page<DirectoryGroup>> ListGroupsAsync(string tenantId, string directoryId, ListOptions? options = null, CancellationToken cancellationToken = default)
    {
        var list = await _t.SendAsync(HttpMethod.Get, DirectoryPath(tenantId, directoryId) + "/groups", (options ?? new()).ToQuery(), null,
            ManagementJsonContext.Default.DirectoryGroupList, cancellationToken).ConfigureAwait(false);
        return new Page<DirectoryGroup>(list.Groups ?? [], list.NextCursor);
    }

    /// <summary>Iterates over every group of a directory.</summary>
    public IAsyncEnumerable<DirectoryGroup> ListAllGroupsAsync(string tenantId, string directoryId, ListOptions? options = null, CancellationToken cancellationToken = default)
    {
        _ = DirectoryPath(tenantId, directoryId);
        var o = options ?? new();
        return Paginator.All(o.Cursor, (c, ct) => ListGroupsAsync(tenantId, directoryId, o with { Cursor = c }, ct), cancellationToken);
    }

    /// <summary>Returns a directory group.</summary>
    public Task<DirectoryGroup> GetGroupAsync(string tenantId, string directoryId, string groupId, CancellationToken cancellationToken = default) =>
        _t.SendAsync(HttpMethod.Get, DirectoryPath(tenantId, directoryId) + ApiPath.Of("groups", ApiPath.Id(groupId, nameof(groupId))), null, null,
            ManagementJsonContext.Default.DirectoryGroup, cancellationToken);

    private static string DirectoryPath(string tenantId, string directoryId) =>
        ApiPath.Of("tenants", ApiPath.Id(tenantId, nameof(tenantId)), "directories", ApiPath.Id(directoryId, nameof(directoryId)));
}
