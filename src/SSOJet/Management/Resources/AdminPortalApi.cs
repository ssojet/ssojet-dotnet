namespace SSOJet.Management;

/// <summary>Creates admin portal sessions and links.</summary>
public sealed class AdminPortalApi
{
    private readonly ManagementTransport _t;

    internal AdminPortalApi(ManagementTransport transport) => _t = transport;

    /// <summary>Starts an admin portal session for a tenant. <paramref name="duration"/>, when set, is passed as is (for example <c>1h</c>).</summary>
    public Task<PortalSession> CreateSessionAsync(string tenantId, string? duration = null, CancellationToken cancellationToken = default) =>
        _t.SendAsync(HttpMethod.Post, SessionPath(tenantId), null,
            ManagementTransport.Serialize(new AdminSessionBody(string.IsNullOrEmpty(duration) ? null : duration), ManagementJsonContext.Default.AdminSessionBody),
            ManagementJsonContext.Default.PortalSession, cancellationToken);

    /// <summary>Returns the tenant's current admin portal session.</summary>
    public Task<PortalSession> GetSessionAsync(string tenantId, CancellationToken cancellationToken = default) =>
        _t.SendAsync(HttpMethod.Get, SessionPath(tenantId), null, null, ManagementJsonContext.Default.PortalSession, cancellationToken);

    /// <summary>Ends the tenant's admin portal session.</summary>
    public Task RevokeSessionAsync(string tenantId, CancellationToken cancellationToken = default) =>
        _t.SendAsync(HttpMethod.Delete, SessionPath(tenantId), null, null, cancellationToken);

    /// <summary>Returns a one-hour admin portal link for a tenant.</summary>
    public Task<PortalSession> GenerateLinkAsync(string tenantId, CancellationToken cancellationToken = default) =>
        _t.SendAsync(HttpMethod.Get, ApiPath.Of("tenants", ApiPath.Id(tenantId, nameof(tenantId)), "portal", "generate_link"), null, null,
            ManagementJsonContext.Default.PortalSession, cancellationToken);

    private static string SessionPath(string tenantId) => ApiPath.Of("tenants", ApiPath.Id(tenantId, nameof(tenantId)), "admin-session");
}
