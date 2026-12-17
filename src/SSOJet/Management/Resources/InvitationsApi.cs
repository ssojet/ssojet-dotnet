namespace SSOJet.Management;

/// <summary>Manages tenant invitations.</summary>
public sealed class InvitationsApi
{
    private readonly ManagementTransport _t;

    internal InvitationsApi(ManagementTransport transport) => _t = transport;

    /// <summary>Invites someone to a tenant.</summary>
    public Task<CreatedInvitation> InviteAsync(string tenantId, InviteRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var path = ApiPath.Of("tenants", ApiPath.Id(tenantId, nameof(tenantId)), "invitations");
        if (string.IsNullOrWhiteSpace(request.Invitee?.Email) || string.IsNullOrWhiteSpace(request.Inviter?.Email) ||
            request.RoleIds is not { Count: > 0 })
        {
            throw new ArgumentException("SSOJet: an invitation needs invitee and inviter emails and at least one role.", nameof(request));
        }

        int? minutes = request.ExpiresIn is { } e && e > TimeSpan.Zero ? (int)Math.Max(1, e.TotalMinutes) : null;
        var body = new InviteBody(request.Invitee, request.Inviter, request.RoleIds, !request.SuppressEmail, minutes);
        return _t.SendAsync(HttpMethod.Post, path, null,
            ManagementTransport.Serialize(body, ManagementJsonContext.Default.InviteBody),
            ManagementJsonContext.Default.CreatedInvitation, cancellationToken);
    }

    /// <summary>Returns one page of a tenant's invitations, newest first.</summary>
    public async Task<Page<Invitation>> ListAsync(string tenantId, ListInvitationsOptions? options = null, CancellationToken cancellationToken = default)
    {
        var path = ApiPath.Of("tenants", ApiPath.Id(tenantId, nameof(tenantId)), "invitations");
        var list = await _t.SendAsync(HttpMethod.Get, path, (options ?? new()).ToQuery(), null,
            ManagementJsonContext.Default.InvitationList, cancellationToken).ConfigureAwait(false);
        return new Page<Invitation>(list.Invitation ?? list.Invitations ?? [], list.NextCursor);
    }

    /// <summary>Iterates over every invitation of a tenant matching <paramref name="options"/>.</summary>
    public IAsyncEnumerable<Invitation> ListAllAsync(string tenantId, ListInvitationsOptions? options = null, CancellationToken cancellationToken = default)
    {
        _ = ApiPath.Id(tenantId, nameof(tenantId));
        var o = options ?? new();
        return Paginator.All(o.Cursor, (c, ct) => ListAsync(tenantId, o with { Cursor = c }, ct), cancellationToken);
    }

    /// <summary>Sends the invitation email again with a new link; the old link stops working. The expiry is not extended.</summary>
    public Task<CreatedInvitation> ResendAsync(string tenantId, string invitationId, CancellationToken cancellationToken = default)
    {
        var path = ApiPath.Of("tenants", ApiPath.Id(tenantId, nameof(tenantId)), "invitations", "resend");
        var body = new InvitationIdBody(ApiPath.Id(invitationId, nameof(invitationId)));
        return _t.SendAsync(HttpMethod.Post, path, null,
            ManagementTransport.Serialize(body, ManagementJsonContext.Default.InvitationIdBody),
            ManagementJsonContext.Default.CreatedInvitation, cancellationToken);
    }

    /// <summary>Cancels a pending invitation.</summary>
    public Task RevokeAsync(string tenantId, string invitationId, CancellationToken cancellationToken = default)
    {
        var path = ApiPath.Of("tenants", ApiPath.Id(tenantId, nameof(tenantId)), "invitations");
        var query = new Query().Add("invitation_id", ApiPath.Id(invitationId, nameof(invitationId)));
        return _t.SendAsync(HttpMethod.Delete, path, query, null, cancellationToken);
    }

    /// <summary>Accepts an invitation with the token from its link.</summary>
    public Task<AcceptedInvitation> AcceptAsync(string tenantId, string invitationId, string invitationToken, CancellationToken cancellationToken = default)
    {
        var path = ApiPath.Of("tenants", ApiPath.Id(tenantId, nameof(tenantId)), "invitations", "accept");
        var body = new AcceptInvitationBody(ApiPath.Id(invitationId, nameof(invitationId)), ApiPath.Id(invitationToken, nameof(invitationToken)));
        return _t.SendAsync(HttpMethod.Post, path, null,
            ManagementTransport.Serialize(body, ManagementJsonContext.Default.AcceptInvitationBody),
            ManagementJsonContext.Default.AcceptedInvitation, cancellationToken);
    }
}
