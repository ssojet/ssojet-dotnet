using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using SSOJet.Management;

namespace SSOJet.Tests;

public class ResourceTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public sealed record ApiCase(string Name, Func<SSOJetManagementClient, Task> Call, string Method, string PathAndQuery, string? Body, string Response)
    {
        public override string ToString() => Name;
    }

    private static readonly DateTimeOffset s_from = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    public static TheoryData<ApiCase> Cases => new()
    {
        new ApiCase("users.list", c => c.Users.ListAsync(null, Ct), "GET", "/users", null, """{"users":[]}"""),
        new ApiCase("users.get", c => c.Users.GetAsync("u1", Ct), "GET", "/users/u1", null, """{"id":"u1"}"""),
        new ApiCase("users.create", c => c.Users.CreateAsync(new CreateUserRequest { Email = "a@b.c", FirstName = "A", IsActive = true, Metadata = new JsonObject { ["plan"] = "pro" } }, Ct),
            "POST", "/users", """{"email":"a@b.c","first_name":"A","is_active":true,"user_metadata":{"plan":"pro"}}""", """{"id":"u1"}"""),
        new ApiCase("users.update", c => c.Users.UpdateAsync("u1", new UpdateUserRequest { LastName = "B" }, Ct), "PUT", "/users/u1", """{"last_name":"B"}""", """{"id":"u1"}"""),
        new ApiCase("users.delete", c => c.Users.DeleteAsync("u1", Ct), "DELETE", "/users/u1", null, ""),
        new ApiCase("users.tenants", c => c.Users.ListTenantsAsync("u1", Ct), "GET", "/users/u1/tenants", null, """{"tenants":[]}"""),
        new ApiCase("users.roles", c => c.Users.ListRolesAsync("u1", Ct), "GET", "/users/u1/roles", null, """{}"""),
        new ApiCase("users.permissions", c => c.Users.ListPermissionsAsync("u1", Ct), "GET", "/users/u1/permissions", null, """{"tenants":[]}"""),
        new ApiCase("users.assignRoles", c => c.Users.AssignRolesAsync("u1", "t1", ["r1"], Ct), "PUT", "/users/u1/roles", """{"tenant_id":"t1","role_ids":["r1"]}""", """{"id":"u1"}"""),
        new ApiCase("tenants.list", c => c.Tenants.ListAsync(new ListTenantsOptions { Search = "acme", SearchField = "name" }, Ct), "GET", "/tenants?search=acme&search_field=name", null, """{"tenants":[]}"""),
        new ApiCase("tenants.get", c => c.Tenants.GetAsync("t1", Ct), "GET", "/tenants/t1", null, """{"id":"t1"}"""),
        new ApiCase("tenants.create", c => c.Tenants.CreateAsync(new CreateTenantRequest { Name = "acme", Domains = ["acme.com"], OwnerUserIds = ["u1"], Rules = new TenantRules { AllowProfilesOutsideTenant = true } }, Ct),
            "POST", "/tenants", """{"name":"acme","domains":["acme.com"],"rules":{"allow_profiles_outside_tenant":true},"user_ids":["u1"]}""", """{"id":"t1"}"""),
        new ApiCase("tenants.update", c => c.Tenants.UpdateAsync("t1", new UpdateTenantRequest { DisplayName = "Acme" }, Ct), "PUT", "/tenants/t1", """{"display_name":"Acme"}""", """{"id":"t1"}"""),
        new ApiCase("tenants.delete", c => c.Tenants.DeleteAsync("t1", Ct), "DELETE", "/tenants/t1", null, ""),
        new ApiCase("members.list", c => c.Members.ListAsync("t1", new ListOptions { Limit = 10 }, Ct), "GET", "/tenants/t1/users/list?limit=10", null, """{"users":[]}"""),
        new ApiCase("members.add", c => c.Members.AddAsync("t1", ["u1", "u2"], Ct), "POST", "/tenants/t1/users", """{"user_ids":["u1","u2"]}""", ""),
        new ApiCase("members.remove", c => c.Members.RemoveAsync("t1", ["u1"], Ct), "DELETE", "/tenants/t1/users", """{"user_ids":["u1"]}""", ""),
        new ApiCase("members.roles", c => c.Members.ListRolesAsync("t1", "u1", Ct), "GET", "/tenants/t1/users/u1/roles", null, """{"roles":[]}"""),
        new ApiCase("members.assignRoles", c => c.Members.AssignRolesAsync("t1", "u1", ["r1"], Ct), "POST", "/tenants/t1/users/u1/roles", """{"tenant_id":"t1","role_ids":["r1"]}""", ""),
        new ApiCase("invitations.invite", c => c.Invitations.InviteAsync("t1", new InviteRequest { Invitee = new Person { Email = "i@x.y" }, Inviter = new Person { Email = "o@x.y", FirstName = "O" }, RoleIds = ["r1"], ExpiresIn = TimeSpan.FromHours(2), SuppressEmail = true }, Ct),
            "POST", "/tenants/t1/invitations", """{"invitee":{"email":"i@x.y"},"inviter":{"email":"o@x.y","first_name":"O"},"role_ids":["r1"],"send_invitation_email":false,"expire_in_minutes":120}""", """{"invitation_id":"inv1","invitation_url":"https://x/secret"}"""),
        new ApiCase("invitations.list", c => c.Invitations.ListAsync("t1", null, Ct), "GET", "/tenants/t1/invitations?status=pending", null, """{"invitation":[]}"""),
        new ApiCase("invitations.listStatus", c => c.Invitations.ListAsync("t1", new ListInvitationsOptions { Status = "accepted" }, Ct), "GET", "/tenants/t1/invitations?status=accepted", null, """{"invitations":[]}"""),
        new ApiCase("invitations.resend", c => c.Invitations.ResendAsync("t1", "inv1", Ct), "POST", "/tenants/t1/invitations/resend", """{"invitation_id":"inv1"}""", """{"invitation_id":"inv1"}"""),
        new ApiCase("invitations.revoke", c => c.Invitations.RevokeAsync("t1", "inv 1", Ct), "DELETE", "/tenants/t1/invitations?invitation_id=inv%201", null, ""),
        new ApiCase("invitations.accept", c => c.Invitations.AcceptAsync("t1", "inv1", "tok", Ct), "POST", "/tenants/t1/invitations/accept", """{"invitation_id":"inv1","invitation_token":"tok"}""", """{"accepted":true}"""),
        new ApiCase("roles.list", c => c.Roles.ListAsync(null, Ct), "GET", "/roles", null, """{"roles":[]}"""),
        new ApiCase("roles.get", c => c.Roles.GetAsync("r1", Ct), "GET", "/roles/r1", null, """{"id":"r1"}"""),
        new ApiCase("roles.create", c => c.Roles.CreateAsync(new CreateRoleRequest { Name = "admin" }, Ct), "POST", "/roles", """{"name":"admin","is_active":true}""", """{"id":"r1"}"""),
        new ApiCase("roles.update", c => c.Roles.UpdateAsync("r1", new UpdateRoleRequest { IsActive = false }, Ct), "PUT", "/roles/r1", """{"id":"r1","is_active":false}""", """{"id":"r1"}"""),
        new ApiCase("roles.delete", c => c.Roles.DeleteAsync("r1", Ct), "DELETE", "/roles/r1", null, ""),
        new ApiCase("roles.assignPermissions", c => c.Roles.AssignPermissionsAsync("r1", ["p1"], Ct), "PUT", "/roles/assignpermission", """{"id":"r1","permission_ids":["p1"]}""", """{"id":"r1"}"""),
        new ApiCase("permissions.list", c => c.Permissions.ListAsync(null, Ct), "GET", "/permissions", null, """{"permissions":[]}"""),
        new ApiCase("permissions.get", c => c.Permissions.GetAsync("p1", Ct), "GET", "/permissions/p1", null, """{"id":"p1"}"""),
        new ApiCase("permissions.create", c => c.Permissions.CreateAsync(new CreatePermissionRequest { Name = "read", Description = "d", IsDefault = true }, Ct),
            "POST", "/permissions", """{"name":"read","description":"d","is_active":true,"is_default":true}""", """{"id":"p1"}"""),
        new ApiCase("permissions.update", c => c.Permissions.UpdateAsync("p1", new UpdatePermissionRequest { Name = "r" }, Ct), "PUT", "/permissions/p1", """{"name":"r"}""", """{"id":"p1"}"""),
        new ApiCase("permissions.delete", c => c.Permissions.DeleteAsync("p1", Ct), "DELETE", "/permissions/p1", null, ""),
        new ApiCase("directories.list", c => c.Directories.ListAsync("t1", null, Ct), "GET", "/tenants/t1/directories", null, """{"directories":[]}"""),
        new ApiCase("directories.get", c => c.Directories.GetAsync("t1", "d1", Ct), "GET", "/tenants/t1/directories/d1", null, """{"id":"d1"}"""),
        new ApiCase("directories.users", c => c.Directories.ListUsersAsync("t1", "d1", null, Ct), "GET", "/tenants/t1/directories/d1/users", null, """{"users":[]}"""),
        new ApiCase("directories.user", c => c.Directories.GetUserAsync("t1", "d1", "du1", Ct), "GET", "/tenants/t1/directories/d1/users/du1", null, """{"id":"du1"}"""),
        new ApiCase("directories.groups", c => c.Directories.ListGroupsAsync("t1", "d1", null, Ct), "GET", "/tenants/t1/directories/d1/groups", null, """{"groups":[]}"""),
        new ApiCase("directories.group", c => c.Directories.GetGroupAsync("t1", "d1", "g1", Ct), "GET", "/tenants/t1/directories/d1/groups/g1", null, """{"id":"g1"}"""),
        new ApiCase("adminPortal.create", c => c.AdminPortal.CreateSessionAsync("t1", "1h", Ct), "POST", "/tenants/t1/admin-session", """{"duration":"1h"}""", """{"admin_sso_portal_url":"https://p"}"""),
        new ApiCase("adminPortal.createDefault", c => c.AdminPortal.CreateSessionAsync("t1", null, Ct), "POST", "/tenants/t1/admin-session", """{}""", """{}"""),
        new ApiCase("adminPortal.get", c => c.AdminPortal.GetSessionAsync("t1", Ct), "GET", "/tenants/t1/admin-session", null, """{}"""),
        new ApiCase("adminPortal.revoke", c => c.AdminPortal.RevokeSessionAsync("t1", Ct), "DELETE", "/tenants/t1/admin-session", null, ""),
        new ApiCase("adminPortal.link", c => c.AdminPortal.GenerateLinkAsync("t1", Ct), "GET", "/tenants/t1/portal/generate_link", null, """{}"""),
        new ApiCase("webhooks.list", c => c.Webhooks.ListAsync(Ct), "GET", "/project/webhooks", null, """{"webhooks":[]}"""),
        new ApiCase("webhooks.create", c => c.Webhooks.CreateAsync(new CreateWebhookRequest { Url = "https://h/x", Events = ["user.created"], Secret = "s" }, Ct),
            "POST", "/project/webhooks", """{"url":"https://h/x","events":["user.created"],"is_active":true,"secret_key":"s"}""", """{"id":"w1"}"""),
        new ApiCase("webhooks.update", c => c.Webhooks.UpdateAsync("w1", new UpdateWebhookRequest { Url = "https://h/y", Status = "inactive" }, Ct),
            "PUT", "/project/webhooks/w1", """{"url":"https://h/y","events":[],"status":"inactive"}""", """{"id":"w1"}"""),
        new ApiCase("webhooks.delete", c => c.Webhooks.DeleteAsync("w1", Ct), "DELETE", "/project/webhooks/w1", null, ""),
        new ApiCase("webhooks.test", c => c.Webhooks.TestAsync("w1", "user.created", Ct), "POST", "/project/webhooks/w1/test", """{"event":"user.created"}""", """{"success":true}"""),
        new ApiCase("events.list", c => c.Events.ListAsync(new ListEventsOptions { Names = ["user.created", "user.deleted"], TenantId = "t1", From = s_from, To = s_from.AddDays(1) }, Ct),
            "GET", "/events?event=user.created&event=user.deleted&tenant_id=t1&from=2026-01-02T03%3A04%3A05Z&to=2026-01-03T03%3A04%3A05Z", null, """{"events":[]}"""),
        new ApiCase("events.get", c => c.Events.GetAsync("e1", Ct), "GET", "/events/e1", null, """{"id":"e1"}"""),
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task Each_method_sends_the_expected_request(ApiCase c)
    {
        var api = new FakeApi { Handler = _ => FakeApi.Json(HttpStatusCode.OK, c.Response) };
        await c.Call(api.Client());
        var request = api.ApiRequests.Single();
        Assert.Equal(c.Method, request.Method.Method);
        var query = request.Uri.Query;
        var expectedQuery = c.PathAndQuery.Contains('?', StringComparison.Ordinal) ? "?" + c.PathAndQuery.Split('?')[1] + "&client_id=cid" : "?client_id=cid";
        Assert.Equal("/api/v1" + c.PathAndQuery.Split('?')[0], request.Uri.AbsolutePath);
        Assert.Equal(expectedQuery, query);
        if (c.Body is null)
        {
            Assert.Null(request.Body);
        }
        else
        {
            Assert.Equal("application/json", request.ContentType);
            Assert.True(JsonNode.DeepEquals(JsonNode.Parse(c.Body), JsonNode.Parse(request.Body!)), $"{c.Name}: {request.Body}");
        }
    }

    [Fact]
    public async Task Responses_are_decoded()
    {
        var json = """
        {"id":"u1","email":"a@b.c","first_name":"A","is_active":true,"user_metadata":{"plan":"pro"},
         "created_at":"2026-01-02T03:04:05Z","modified_at":"","last_login_at":"garbage",
         "identities":[{"id":"i1","provider":"okta","created_at":{"weird":1}}],
         "tenants":[{"tenant_id":"t1","tenant_name":"Acme","status":"active","roles":[{"role_id":"r1","role_name":"admin","permissions":["read"]}]}]}
        """;
        var api = new FakeApi { Handler = _ => FakeApi.Json(HttpStatusCode.OK, json) };
        var user = await api.Client().Users.GetAsync("u1", Ct);
        Assert.Equal("a@b.c", user.Email);
        Assert.Equal("A", user.FirstName);
        Assert.True(user.IsActive);
        Assert.Equal("pro", user.Metadata!["plan"]!.GetValue<string>());
        Assert.Equal(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero), user.CreatedAt);
        Assert.Null(user.ModifiedAt);
        Assert.Null(user.LastLoginAt);
        Assert.Null(user.Identities![0].CreatedAt);
        var membership = user.Membership("t1");
        Assert.Equal("admin", membership!.Roles![0].Name);
        Assert.Equal(["read"], membership.Roles[0].Permissions!);
        Assert.Null(user.Membership("t2"));
    }

    [Fact]
    public async Task Directory_users_use_scim_names()
    {
        var json = """{"id":"du","directory_id":"d","userName":"jane","displayName":"Jane","externalId":"x","active":true,"name":{"givenName":"Jane","familyName":"Doe"},"emails":[{"value":"j@x.y","primary":true,"type":"work"}],"phoneNumbers":[{"value":"1"}],"raw_attributes":{"a":1}}""";
        var api = new FakeApi { Handler = _ => FakeApi.Json(HttpStatusCode.OK, json) };
        var u = await api.Client().Directories.GetUserAsync("t", "d", "du", Ct);
        Assert.Equal("jane", u.UserName);
        Assert.Equal("Doe", u.Name!.FamilyName);
        Assert.True(u.Emails![0].Primary);
        Assert.Equal("1", u.PhoneNumbers![0].Value);
        Assert.Equal(1, u.RawAttributes!["a"]!.GetValue<int>());
    }

    [Fact]
    public async Task Secrets_are_redacted_from_ToString()
    {
        var api = new FakeApi { Handler = _ => FakeApi.Json(HttpStatusCode.OK, """{"invitation_id":"i","invitation_url":"https://x/SECRETLINK","admin_sso_portal_url":"https://p/SECRETLINK","admin_session_token":"SECRETLINK","id":"w","secret":"SECRETLINK","url":"https://h"}""") };
        var client = api.Client();
        Assert.DoesNotContain("SECRETLINK", (await client.Invitations.ResendAsync("t", "i", Ct)).ToString());
        Assert.DoesNotContain("SECRETLINK", (await client.AdminPortal.GetSessionAsync("t", Ct)).ToString());
        Assert.DoesNotContain("SECRETLINK", (await client.Webhooks.CreateAsync(new CreateWebhookRequest { Url = "https://h" }, Ct)).ToString());
    }

    [Fact]
    public async Task Pagination_follows_cursors()
    {
        var api = new FakeApi
        {
            Handler = r => r.Uri.Query.Contains("cursor=c2", StringComparison.Ordinal)
                ? FakeApi.Json(HttpStatusCode.OK, """{"users":[{"id":"3"}],"next_cursor":""}""")
                : r.Uri.Query.Contains("cursor=c1", StringComparison.Ordinal)
                    ? FakeApi.Json(HttpStatusCode.OK, """{"users":[{"id":"2"}],"next_cursor":"c2"}""")
                    : FakeApi.Json(HttpStatusCode.OK, """{"users":[{"id":"1"}],"next_cursor":"c1"}"""),
        };
        var ids = new List<string>();
        await foreach (var u in api.Client().Users.ListAllAsync(new ListUsersOptions { Limit = 1, Email = "a@b.c" }, Ct))
        {
            ids.Add(u.Id);
        }

        Assert.Equal(["1", "2", "3"], ids);
        var requests = api.ApiRequests.ToList();
        Assert.Equal(3, requests.Count);
        Assert.All(requests, r => Assert.Contains("email=a%40b.c", r.Uri.Query, StringComparison.Ordinal));
        Assert.Contains("cursor=c2", requests[2].Uri.Query, StringComparison.Ordinal);
    }

    [Fact]
    public async Task First_page_reports_has_more()
    {
        var api = new FakeApi { Handler = _ => FakeApi.Json(HttpStatusCode.OK, """{"tenants":[{"id":"t"}],"next_cursor":"n"}""") };
        var page = await api.Client().Tenants.ListAsync(null, Ct);
        Assert.True(page.HasMore);
        Assert.Equal("n", page.NextCursor);
    }

    [Fact]
    public async Task Pagination_stops_on_a_repeated_cursor()
    {
        var api = new FakeApi { Handler = _ => FakeApi.Json(HttpStatusCode.OK, """{"roles":[{"id":"r"}],"next_cursor":"same"}""") };
        var ex = await Assert.ThrowsAsync<SSOJetException>(async () =>
        {
            await foreach (var _ in api.Client().Roles.ListAllAsync(null, Ct))
            {
            }
        });
        Assert.Contains("same cursor", ex.Message);
        Assert.Equal(2, api.ApiRequests.Count());
    }

    public static TheoryData<string, Func<SSOJetManagementClient, IAsyncEnumerable<object>>, string> AllLists => new()
    {
        { "tenants", c => c.Tenants.ListAllAsync(null, Ct), """{"tenants":[{"id":"a"}]}""" },
        { "members", c => c.Members.ListAllAsync("t", null, Ct), """{"users":[{"id":"a"}]}""" },
        { "invitations", c => c.Invitations.ListAllAsync("t", null, Ct), """{"invitation":[{"id":"a"}]}""" },
        { "permissions", c => c.Permissions.ListAllAsync(null, Ct), """{"permissions":[{"id":"a"}]}""" },
        { "dirUsers", c => c.Directories.ListAllUsersAsync("t", "d", null, Ct), """{"users":[{"id":"a"}]}""" },
        { "dirGroups", c => c.Directories.ListAllGroupsAsync("t", "d", null, Ct), """{"groups":[{"id":"a"}]}""" },
        { "events", c => c.Events.ListAllAsync(null, Ct), """{"events":[{"id":"a"}]}""" },
        { "roles", c => c.Roles.ListAllAsync(null, Ct), """{"roles":[{"id":"a"}]}""" },
        { "users", c => c.Users.ListAllAsync(null, Ct), """{"users":[{"id":"a"}]}""" },
    };

    [Theory]
    [MemberData(nameof(AllLists))]
    public async Task Every_list_has_an_async_enumerable(string name, Func<SSOJetManagementClient, IAsyncEnumerable<object>> list, string response)
    {
        var api = new FakeApi { Handler = _ => FakeApi.Json(HttpStatusCode.OK, response) };
        var count = 0;
        await foreach (var _ in list(api.Client()))
        {
            count++;
        }

        Assert.True(count == 1, name);
    }

    [Fact]
    public async Task Request_validation_happens_before_any_request()
    {
        var api = new FakeApi();
        var c = api.Client();
        await Assert.ThrowsAsync<ArgumentException>(() => c.Tenants.CreateAsync(new CreateTenantRequest { Name = "a", Domains = [] }, Ct));
        await Assert.ThrowsAsync<ArgumentException>(() => c.Members.AddAsync("t", [], Ct));
        await Assert.ThrowsAsync<ArgumentException>(() => c.Members.RemoveAsync("t", ["ok", ".."], Ct));
        await Assert.ThrowsAsync<ArgumentException>(() => c.Invitations.InviteAsync("t", new InviteRequest { Invitee = new Person { Email = "a@b.c" }, Inviter = new Person { Email = "" }, RoleIds = ["r"] }, Ct));
        await Assert.ThrowsAsync<ArgumentException>(() => c.Users.CreateAsync(new CreateUserRequest { Email = " " }, Ct));
        await Assert.ThrowsAsync<ArgumentException>(() => c.Webhooks.CreateAsync(new CreateWebhookRequest { Url = "" }, Ct));
        Assert.Throws<ArgumentException>(() => c.Members.ListAllAsync("", null, Ct));
        Assert.Throws<ArgumentException>(() => c.Directories.ListAllUsersAsync("t", "..", null, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => c.Users.CreateAsync(null!, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => c.Users.UpdateAsync("u", null!, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => c.Tenants.CreateAsync(null!, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => c.Tenants.UpdateAsync("t", null!, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => c.Roles.CreateAsync(null!, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => c.Roles.UpdateAsync("r", null!, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => c.Permissions.CreateAsync(null!, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => c.Permissions.UpdateAsync("p", null!, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => c.Invitations.InviteAsync("t", null!, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => c.Webhooks.CreateAsync(null!, Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => c.Webhooks.UpdateAsync("w", null!, Ct));
        Assert.Empty(api.Requests);
    }
}
