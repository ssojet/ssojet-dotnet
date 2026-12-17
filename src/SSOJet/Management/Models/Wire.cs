using System.Text.Json.Serialization;

namespace SSOJet.Management;

// Request bodies and list envelopes as they travel on the wire.

internal sealed record TokenRequest(string GrantType, string ClientId, string ClientSecret, string Scope);

internal sealed record TokenResponse
{
    public string? AccessToken { get; init; }

    public double? ExpiresIn { get; init; }
}

internal sealed record UserList(IReadOnlyList<User>? Users, string? NextCursor);

internal sealed record UserTenantList(IReadOnlyList<UserTenant>? Tenants);

internal sealed record TenantList(IReadOnlyList<Tenant>? Tenants, string? NextCursor);

internal sealed record RoleList(IReadOnlyList<Role>? Roles, string? NextCursor);

internal sealed record PermissionList(IReadOnlyList<Permission>? Permissions, string? NextCursor);

internal sealed record DirectoryList(IReadOnlyList<ScimDirectory>? Directories, string? NextCursor);

internal sealed record DirectoryUserList(IReadOnlyList<DirectoryUser>? Users, string? NextCursor);

internal sealed record DirectoryGroupList(IReadOnlyList<DirectoryGroup>? Groups, string? NextCursor);

internal sealed record InvitationList(IReadOnlyList<Invitation>? Invitation, IReadOnlyList<Invitation>? Invitations, string? NextCursor);

internal sealed record EventList(IReadOnlyList<AuditEvent>? Events, string? NextCursor);

internal sealed record WebhookList(IReadOnlyList<Webhook>? Webhooks, string? NextCursor);

internal sealed record AssignRolesBody(string TenantId, IReadOnlyList<string> RoleIds);

internal sealed record UserIdsBody(IReadOnlyList<string> UserIds);

internal sealed record UpdateRoleBody(
    string Id,
    string? Name,
    string? Description,
    bool? IsActive,
    IReadOnlyList<string>? PermissionIds);

internal sealed record AssignPermissionsBody(string Id, IReadOnlyList<string> PermissionIds);

internal sealed record InviteBody(
    Person Invitee,
    Person Inviter,
    IReadOnlyList<string> RoleIds,
    [property: JsonPropertyName("send_invitation_email")] bool SendInvitationEmail,
    [property: JsonPropertyName("expire_in_minutes")] int? ExpireInMinutes);

internal sealed record InvitationIdBody(string InvitationId);

internal sealed record AcceptInvitationBody(string InvitationId, string InvitationToken);

internal sealed record AdminSessionBody(string? Duration);

internal sealed record WebhookTestBody(string? Event);

