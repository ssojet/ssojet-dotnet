using Microsoft.Extensions.Options;

namespace SSOJet.Management;

/// <summary>
/// SSOJet Management API client: users, tenants and their members, invitations, roles,
/// permissions, directories, the admin portal, webhooks and events.
/// </summary>
/// <remarks>
/// <para>
/// The client authenticates with the client credentials of a machine-to-machine application. The
/// access token is fetched on first use, cached, renewed shortly before it expires, and fetched
/// once for any number of concurrent callers. It is thread-safe: create one and share it, or
/// register it with <c>services.AddSSOJetManagement(...)</c>.
/// </para>
/// <para>
/// The client holds credentials that can act on every tenant of the environment: use it from
/// server code only, and check that the signed-in user may perform an action before performing it
/// on their behalf.
/// </para>
/// </remarks>
public sealed class SSOJetManagementClient
{
    /// <summary>The name of the <see cref="HttpClient"/> registered by <c>AddSSOJetManagement</c>.</summary>
    public const string HttpClientName = "SSOJet.Management";

    /// <summary>
    /// Creates a client that sends every request with <paramref name="httpClient"/>. Use a long-lived
    /// client (for example one with <see cref="SocketsHttpHandler.PooledConnectionLifetime"/> set).
    /// </summary>
    public SSOJetManagementClient(HttpClient httpClient, SSOJetManagementOptions options)
        : this(Required(httpClient), options, TimeProvider.System)
    {
    }

    /// <summary>
    /// Creates a client that takes an <see cref="HttpClient"/> named <see cref="HttpClientName"/>
    /// from <paramref name="httpClientFactory"/> for every request, so handler rotation applies.
    /// </summary>
    public SSOJetManagementClient(IHttpClientFactory httpClientFactory, IOptions<SSOJetManagementOptions> options)
        : this(FromFactory(httpClientFactory), Required(options).Value, TimeProvider.System)
    {
    }

    internal SSOJetManagementClient(Func<HttpClient> httpClient, SSOJetManagementOptions options, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(options);
        Transport = new ManagementTransport(httpClient, options, timeProvider);
        Users = new UsersApi(Transport);
        Tenants = new TenantsApi(Transport);
        Members = new MembersApi(Transport);
        Invitations = new InvitationsApi(Transport);
        Roles = new RolesApi(Transport);
        Permissions = new PermissionsApi(Transport);
        Directories = new DirectoriesApi(Transport);
        AdminPortal = new AdminPortalApi(Transport);
        Webhooks = new WebhooksApi(Transport);
        Events = new EventsApi(Transport);
    }

    /// <summary>Users.</summary>
    public UsersApi Users { get; }

    /// <summary>Tenants (organizations).</summary>
    public TenantsApi Tenants { get; }

    /// <summary>Tenant members.</summary>
    public MembersApi Members { get; }

    /// <summary>Tenant invitations.</summary>
    public InvitationsApi Invitations { get; }

    /// <summary>Roles.</summary>
    public RolesApi Roles { get; }

    /// <summary>Permissions.</summary>
    public PermissionsApi Permissions { get; }

    /// <summary>SCIM directories and what they provisioned.</summary>
    public DirectoriesApi Directories { get; }

    /// <summary>Admin portal sessions and links.</summary>
    public AdminPortalApi AdminPortal { get; }

    /// <summary>Webhook endpoints.</summary>
    public WebhooksApi Webhooks { get; }

    /// <summary>The event log.</summary>
    public EventsApi Events { get; }

    internal ManagementTransport Transport { get; }

    private static Func<HttpClient> Required(HttpClient httpClient)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        return () => httpClient;
    }

    private static IOptions<SSOJetManagementOptions> Required(IOptions<SSOJetManagementOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options;
    }

    private static Func<HttpClient> FromFactory(IHttpClientFactory factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        return () => factory.CreateClient(HttpClientName);
    }
}
