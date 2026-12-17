namespace SSOJet.Management;

/// <summary>Manages tenants.</summary>
public sealed class TenantsApi
{
    private readonly ManagementTransport _t;

    internal TenantsApi(ManagementTransport transport) => _t = transport;

    /// <summary>Returns one page of tenants, newest first.</summary>
    public async Task<Page<Tenant>> ListAsync(ListTenantsOptions? options = null, CancellationToken cancellationToken = default)
    {
        var list = await _t.SendAsync(HttpMethod.Get, "/tenants", (options ?? new()).ToQuery(), null,
            ManagementJsonContext.Default.TenantList, cancellationToken).ConfigureAwait(false);
        return new Page<Tenant>(list.Tenants ?? [], list.NextCursor);
    }

    /// <summary>Iterates over every tenant matching <paramref name="options"/>.</summary>
    public IAsyncEnumerable<Tenant> ListAllAsync(ListTenantsOptions? options = null, CancellationToken cancellationToken = default)
    {
        var o = options ?? new();
        return Paginator.All(o.Cursor, (c, ct) => ListAsync(o with { Cursor = c }, ct), cancellationToken);
    }

    /// <summary>Returns a tenant.</summary>
    public Task<Tenant> GetAsync(string tenantId, CancellationToken cancellationToken = default) =>
        _t.SendAsync(HttpMethod.Get, ApiPath.Of("tenants", ApiPath.Id(tenantId, nameof(tenantId))), null, null,
            ManagementJsonContext.Default.Tenant, cancellationToken);

    /// <summary>Creates a tenant.</summary>
    public Task<Tenant> CreateAsync(CreateTenantRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.Name) || request.Domains is not { Count: > 0 })
        {
            throw new ArgumentException("SSOJet: a tenant needs a name and at least one domain.", nameof(request));
        }

        return _t.SendAsync(HttpMethod.Post, "/tenants", null,
            ManagementTransport.Serialize(request, ManagementJsonContext.Default.CreateTenantRequest),
            ManagementJsonContext.Default.Tenant, cancellationToken);
    }

    /// <summary>Changes a tenant.</summary>
    public Task<Tenant> UpdateAsync(string tenantId, UpdateTenantRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return _t.SendAsync(HttpMethod.Put, ApiPath.Of("tenants", ApiPath.Id(tenantId, nameof(tenantId))), null,
            ManagementTransport.Serialize(request, ManagementJsonContext.Default.UpdateTenantRequest),
            ManagementJsonContext.Default.Tenant, cancellationToken);
    }

    /// <summary>Deletes a tenant.</summary>
    public Task DeleteAsync(string tenantId, CancellationToken cancellationToken = default) =>
        _t.SendAsync(HttpMethod.Delete, ApiPath.Of("tenants", ApiPath.Id(tenantId, nameof(tenantId))), null, null, cancellationToken);
}
