using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using SSOJet.Management;

namespace SSOJet.Tests;

public class TransportTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Token_request_uses_client_credentials_with_exact_json_content_type()
    {
        var api = new FakeApi { Handler = _ => FakeApi.Json(HttpStatusCode.OK, """{"id":"u1","email":"a@b.c"}""") };
        await api.Client().Users.GetAsync("u1", Ct);

        var token = api.Requests.First();
        Assert.Equal(HttpMethod.Post, token.Method);
        Assert.Equal("https://api.test/api/v1/oauth2/token", token.Uri.ToString());
        Assert.Equal("application/json", token.ContentType);
        using var doc = JsonDocument.Parse(token.Body!);
        Assert.Equal("client_credentials", doc.RootElement.GetProperty("grant_type").GetString());
        Assert.Equal("cid", doc.RootElement.GetProperty("client_id").GetString());
        Assert.Equal("super-secret-value", doc.RootElement.GetProperty("client_secret").GetString());
        Assert.Equal("sys_owner", doc.RootElement.GetProperty("scope").GetString());

        var call = api.ApiRequests.Single();
        Assert.Equal("Bearer tok1", call.Authorization);
        Assert.Equal("https://api.test/api/v1/users/u1?client_id=cid", call.Uri.AbsoluteUri);
        Assert.StartsWith("ssojet-dotnet/", call.UserAgent);
    }

    [Fact]
    public async Task Token_is_cached_and_fetched_once_for_concurrent_callers()
    {
        var api = new FakeApi { TokenDelay = TimeSpan.FromMilliseconds(50), Handler = _ => FakeApi.Json(HttpStatusCode.OK, """{"id":"u"}""") };
        var client = api.Client();
        await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => client.Users.GetAsync("u", Ct)));
        await client.Users.GetAsync("u", Ct);
        Assert.Equal(1, api.TokenRequests);
    }

    [Fact]
    public async Task Token_is_renewed_before_it_expires()
    {
        var time = new ManualTime(DateTimeOffset.UnixEpoch.AddYears(50));
        var api = new FakeApi { Handler = _ => FakeApi.Json(HttpStatusCode.OK, """{"id":"u"}""") };
        var client = api.Client(time: time);
        await client.Users.GetAsync("u", Ct);
        time.Now += TimeSpan.FromMinutes(58);
        await client.Users.GetAsync("u", Ct);
        Assert.Equal(1, api.TokenRequests);
        time.Now += TimeSpan.FromMinutes(1.5); // inside the 60 s margin
        await client.Users.GetAsync("u", Ct);
        Assert.Equal(2, api.TokenRequests);
        Assert.Equal("Bearer tok2", api.ApiRequests.Last().Authorization);
    }

    [Fact]
    public async Task Short_lived_token_and_missing_expiry_are_handled()
    {
        var api = new FakeApi
        {
            TokenHandler = n => FakeApi.Json(HttpStatusCode.OK, $$"""{"access_token":"t{{n}}"}"""),
            Handler = _ => FakeApi.Json(HttpStatusCode.OK, """{"id":"u"}"""),
        };
        await api.Client().Users.GetAsync("u", Ct);
        Assert.Equal(1, api.TokenRequests);
    }

    [Fact]
    public async Task A_refused_token_is_renewed_once()
    {
        var calls = 0;
        var api = new FakeApi
        {
            Handler = r => Interlocked.Increment(ref calls) == 1
                ? FakeApi.Json(HttpStatusCode.Unauthorized, """{"error":"invalid_token"}""")
                : FakeApi.Json(HttpStatusCode.OK, """{"id":"u"}"""),
        };
        var user = await api.Client().Users.GetAsync("u", Ct);
        Assert.Equal("u", user.Id);
        Assert.Equal(2, api.TokenRequests);
        Assert.Equal("Bearer tok2", api.ApiRequests.Last().Authorization);
    }

    [Fact]
    public async Task A_second_401_is_thrown_as_authentication_error()
    {
        var api = new FakeApi { Handler = _ => FakeApi.Json(HttpStatusCode.Unauthorized, """{"error":"invalid_token","error_description":"nope"}""") };
        var ex = await Assert.ThrowsAsync<SSOJetAuthenticationException>(() => api.Client(maxRetries: 3).Users.GetAsync("u", Ct));
        Assert.Equal(2, api.ApiRequests.Count());
        Assert.Equal("invalid_token", ex.Error);
        Assert.DoesNotContain("super-secret-value", ex.Message);
        Assert.DoesNotContain("tok1", ex.Message);
        Assert.DoesNotContain("tok2", ex.Message);
    }

    [Fact]
    public async Task Token_endpoint_errors_are_typed_and_never_contain_the_secret()
    {
        var api = new FakeApi { TokenHandler = _ => FakeApi.Json(HttpStatusCode.Unauthorized, """{"error":"invalid_client","error_description":"bad client"}""") };
        var ex = await Assert.ThrowsAsync<SSOJetAuthenticationException>(() => api.Client().Users.GetAsync("u", Ct));
        Assert.Equal("/oauth2/token", ex.Path);
        Assert.Equal("invalid_client", ex.Error);
        Assert.DoesNotContain("super-secret-value", ex.ToString());
    }

    [Theory]
    [InlineData("""{"token_type":"Bearer"}""")]
    [InlineData("not json")]
    public async Task Token_response_without_access_token_fails(string body)
    {
        var api = new FakeApi { TokenHandler = _ => FakeApi.Json(HttpStatusCode.OK, body) };
        var ex = await Assert.ThrowsAsync<SSOJetException>(() => api.Client().Users.GetAsync("u", Ct));
        Assert.Contains("access_token", ex.Message);
    }

    [Fact]
    public async Task Token_network_failure_is_a_network_exception()
    {
        var api = new FakeApi { TokenHandler = _ => throw new HttpRequestException("connection refused") };
        await Assert.ThrowsAsync<SSOJetNetworkException>(() => api.Client().Users.GetAsync("u", Ct));
    }

    [Theory]
    [InlineData("a/b", "/users/a%2Fb")]
    [InlineData("a?b=c#d", "/users/a%3Fb%3Dc%23d")]
    [InlineData("é ü", "/users/%C3%A9%20%C3%BC")]
    [InlineData("%2e%2e", "/users/%252e%252e")]
    public async Task Path_segments_are_escaped(string id, string expectedPath)
    {
        var api = new FakeApi { Handler = _ => FakeApi.Json(HttpStatusCode.OK, """{"id":"x"}""") };
        await api.Client().Users.GetAsync(id, Ct);
        Assert.Equal("/api/v1" + expectedPath, api.ApiRequests.Single().Uri.AbsolutePath);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(".")]
    [InlineData("..")]
    public async Task Invalid_ids_are_refused_before_any_request(string id)
    {
        var api = new FakeApi();
        await Assert.ThrowsAsync<ArgumentException>(() => api.Client().Users.GetAsync(id, Ct));
        Assert.Empty(api.Requests);
    }

    [Fact]
    public async Task Query_values_are_encoded_and_client_id_is_added()
    {
        var api = new FakeApi { Handler = _ => FakeApi.Json(HttpStatusCode.OK, """{"users":[]}""") };
        await api.Client().Users.ListAsync(new ListUsersOptions { Email = "a+b@c.d", Search = "x&y=z", SearchField = "email", Limit = 5, Cursor = "c/1" }, Ct);
        Assert.Equal("?limit=5&cursor=c%2F1&email=a%2Bb%40c.d&search=x%26y%3Dz&search_field=email&client_id=cid", api.ApiRequests.Single().Uri.Query);
    }

    public static TheoryData<HttpStatusCode, string, Type, string> Errors => new()
    {
        { HttpStatusCode.NotFound, """{"error":"not_found","error_description":"no user"}""", typeof(SSOJetNotFoundException), "not_found" },
        { HttpStatusCode.TooManyRequests, "{}", typeof(SSOJetRateLimitException), "rate_limited" },
        { HttpStatusCode.Unauthorized, """{"error":"too_many","error_code":1030}""", typeof(SSOJetRateLimitException), "rate_limited" },
        { HttpStatusCode.Unauthorized, """{"error":"x","error_code":"1030"}""", typeof(SSOJetRateLimitException), "rate_limited" },
        { HttpStatusCode.Conflict, """{"error":"conflict","error_description":"cannot remove the last owner"}""", typeof(SSOJetConflictException), "last_owner" },
        { HttpStatusCode.BadRequest, """{"error":"invalid_request"}""", typeof(SSOJetValidationException), "invalid_request" },
        { HttpStatusCode.UnprocessableEntity, """{"message":"bad"}""", typeof(SSOJetValidationException), "unprocessable_entity" },
        { HttpStatusCode.Forbidden, "plain text", typeof(SSOJetAuthenticationException), "forbidden" },
        { HttpStatusCode.InternalServerError, "", typeof(SSOJetApiException), "internal_server_error" },
        { (HttpStatusCode)599, "[]", typeof(SSOJetApiException), "http_599" },
    };

    [Theory]
    [MemberData(nameof(Errors))]
    public async Task Errors_are_mapped_to_typed_exceptions(HttpStatusCode status, string body, Type type, string error)
    {
        var api = new FakeApi
        {
            Handler = _ =>
            {
                var r = FakeApi.Json(status, body);
                r.Headers.Add("X-Request-Id", "req-1");
                return r;
            },
        };
        var ex = await Assert.ThrowsAnyAsync<SSOJetApiException>(() => api.Client().Tenants.DeleteAsync("t1", Ct));
        Assert.IsType(type, ex);
        Assert.Equal(error, ex.Error);
        Assert.Equal(status, ex.StatusCode);
        Assert.Equal("DELETE", ex.Method);
        Assert.Equal("/tenants/t1", ex.Path);
        Assert.Equal("req-1", ex.RequestId);
        Assert.Contains("req-1", ex.Message);
    }

    [Fact]
    public async Task Long_error_descriptions_are_truncated()
    {
        var api = new FakeApi { Handler = _ => FakeApi.Json(HttpStatusCode.BadRequest, JsonSerializer.Serialize(new Dictionary<string, string> { ["error_description"] = new string('x', 2000) })) };
        var ex = await Assert.ThrowsAsync<SSOJetValidationException>(() => api.Client().Users.GetAsync("u", Ct));
        Assert.Equal(515, ex.ErrorDescription!.Length);
    }

    [Fact]
    public async Task Retries_are_off_by_default()
    {
        var api = new FakeApi { Handler = _ => FakeApi.Json(HttpStatusCode.ServiceUnavailable, "{}") };
        await Assert.ThrowsAsync<SSOJetApiException>(() => api.Client().Users.GetAsync("u", Ct));
        Assert.Single(api.ApiRequests);
    }

    [Fact]
    public async Task Opt_in_retries_idempotent_requests_with_backoff()
    {
        var calls = 0;
        var delays = new List<TimeSpan>();
        var api = new FakeApi
        {
            Handler = _ => Interlocked.Increment(ref calls) < 3
                ? FakeApi.Json(HttpStatusCode.BadGateway, "{}")
                : FakeApi.Json(HttpStatusCode.OK, """{"id":"u"}"""),
        };
        var user = await api.Client(maxRetries: 3, delays: delays).Users.GetAsync("u", Ct);
        Assert.Equal("u", user.Id);
        Assert.Equal(3, api.ApiRequests.Count());
        Assert.Equal(2, delays.Count);
        Assert.InRange(delays[0], TimeSpan.FromMilliseconds(50), TimeSpan.FromMilliseconds(100));
        Assert.InRange(delays[1], TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(200));
    }

    [Fact]
    public async Task Retries_stop_after_max_and_backoff_is_capped()
    {
        var delays = new List<TimeSpan>();
        var api = new FakeApi { Handler = _ => FakeApi.Json(HttpStatusCode.GatewayTimeout, "{}") };
        await Assert.ThrowsAsync<SSOJetApiException>(() => api.Client(maxRetries: 8, delays: delays).Users.GetAsync("u", Ct));
        Assert.Equal(9, api.ApiRequests.Count());
        Assert.All(delays, d => Assert.True(d <= TimeSpan.FromSeconds(2)));
    }

    [Fact]
    public async Task Non_idempotent_requests_are_not_retried_after_server_errors()
    {
        var api = new FakeApi { Handler = _ => FakeApi.Json(HttpStatusCode.InternalServerError, "{}") };
        await Assert.ThrowsAsync<SSOJetApiException>(() => api.Client(maxRetries: 3).Users.CreateAsync(new CreateUserRequest { Email = "a@b.c" }, Ct));
        Assert.Single(api.ApiRequests);
    }

    [Fact]
    public async Task Rate_limited_requests_are_retried_honouring_retry_after()
    {
        var calls = 0;
        var delays = new List<TimeSpan>();
        var api = new FakeApi
        {
            Handler = _ =>
            {
                if (Interlocked.Increment(ref calls) == 1)
                {
                    var r = FakeApi.Json(HttpStatusCode.TooManyRequests, "{}");
                    r.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(1));
                    return r;
                }

                if (calls == 2)
                {
                    var r = FakeApi.Json(HttpStatusCode.Unauthorized, """{"error_code":1030}""");
                    r.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(60));
                    return r;
                }

                return FakeApi.Json(HttpStatusCode.OK, """{"id":"u"}""");
            },
        };
        await api.Client(maxRetries: 2, delays: delays).Users.CreateAsync(new CreateUserRequest { Email = "a@b.c" }, Ct);
        Assert.Equal([TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2)], delays);
        Assert.Equal(1, api.TokenRequests); // a 1030 is not a refused token
    }

    [Fact]
    public async Task Rate_limit_without_retries_exposes_retry_after()
    {
        var api = new FakeApi
        {
            Handler = _ =>
            {
                var r = FakeApi.Json(HttpStatusCode.TooManyRequests, "{}");
                r.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(7));
                return r;
            },
        };
        var ex = await Assert.ThrowsAsync<SSOJetRateLimitException>(() => api.Client().Users.GetAsync("u", Ct));
        Assert.Equal(TimeSpan.FromSeconds(7), ex.RetryAfter);
    }

    [Fact]
    public void Retry_after_dates_are_parsed()
    {
        var now = DateTimeOffset.UtcNow;
        Assert.Equal(TimeSpan.FromSeconds(30), ManagementTransport.ParseRetryAfter(new(now.AddSeconds(30)), now));
        Assert.Null(ManagementTransport.ParseRetryAfter(new(now.AddSeconds(-30)), now));
        Assert.Null(ManagementTransport.ParseRetryAfter(new(TimeSpan.Zero), now));
        Assert.Null(ManagementTransport.ParseRetryAfter(null, now));
    }

    [Fact]
    public async Task Network_failures_are_retried_for_idempotent_requests_only()
    {
        var api = new FakeApi { Handler = _ => throw new HttpRequestException("reset") };
        var ex = await Assert.ThrowsAsync<SSOJetNetworkException>(() => api.Client(maxRetries: 2).Users.GetAsync("u", Ct));
        Assert.IsType<HttpRequestException>(ex.InnerException);
        Assert.Equal(3, api.ApiRequests.Count());

        var post = new FakeApi { Handler = _ => throw new HttpRequestException("reset") };
        await Assert.ThrowsAsync<SSOJetNetworkException>(() => post.Client(maxRetries: 2).Users.CreateAsync(new CreateUserRequest { Email = "a@b.c" }, Ct));
        Assert.Single(post.ApiRequests);
    }

    [Fact]
    public async Task Timeouts_are_network_errors()
    {
        var api = new FakeApi { Handler = _ => throw new TaskCanceledException("timeout") };
        var ex = await Assert.ThrowsAsync<SSOJetNetworkException>(() => api.Client().Users.GetAsync("u", Ct));
        Assert.Contains("timed out", ex.Message);
    }

    [Fact]
    public async Task Cancellation_is_propagated()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var api = new FakeApi();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => api.Client().Users.GetAsync("u", cts.Token));
    }

    [Fact]
    public async Task Bad_or_empty_success_bodies_fail_clearly()
    {
        var api = new FakeApi { Handler = _ => FakeApi.Json(HttpStatusCode.OK, "not json") };
        var ex = await Assert.ThrowsAsync<SSOJetException>(() => api.Client().Users.GetAsync("u", Ct));
        Assert.IsType<JsonException>(ex.InnerException, exactMatch: false);

        var empty = new FakeApi { Handler = _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([]) } };
        await Assert.ThrowsAsync<SSOJetException>(() => empty.Client().Users.GetAsync("u", Ct));

        var nil = new FakeApi { Handler = _ => FakeApi.Json(HttpStatusCode.OK, "null") };
        await Assert.ThrowsAsync<SSOJetException>(() => nil.Client().Users.GetAsync("u", Ct));
    }

    [Fact]
    public async Task Oversized_responses_are_refused()
    {
        var api = new FakeApi { Handler = _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[ManagementTransport.MaxResponseBytes + 1]) } };
        var ex = await Assert.ThrowsAsync<SSOJetException>(() => api.Client().Users.GetAsync("u", Ct));
        Assert.Contains("10 MiB", ex.Message);
    }

    [Fact]
    public async Task Delete_accepts_empty_body()
    {
        var api = new FakeApi { Handler = _ => new HttpResponseMessage(HttpStatusCode.NoContent) };
        await api.Client().Users.DeleteAsync("u", Ct);
        Assert.Equal(HttpMethod.Delete, api.ApiRequests.Single().Method);
    }

    [Theory]
    [InlineData("", "s", "https://api.test")]
    [InlineData("c", "", "https://api.test")]
    [InlineData("c", "s", "http://api.example.com")]
    [InlineData("c", "s", "https://api.test/?x=1")]
    [InlineData("c", "s", "https://user:pw@api.test/")]
    public void Invalid_options_are_refused(string id, string secret, string baseUrl)
    {
        var options = new SSOJetManagementOptions { ClientId = id, ClientSecret = secret, BaseUrl = new Uri(baseUrl) };
        Assert.Throws<ArgumentException>(() => new SSOJetManagementClient(new HttpClient(), options));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(11)]
    public void Invalid_retry_options_are_refused(int retries)
    {
        var options = new SSOJetManagementOptions { ClientId = "c", ClientSecret = "s", Retry = new RetryOptions { MaxRetries = retries } };
        Assert.Throws<ArgumentOutOfRangeException>(() => new SSOJetManagementClient(new HttpClient(), options));
        var delays = new SSOJetManagementOptions { ClientId = "c", ClientSecret = "s", Retry = new RetryOptions { MinDelay = TimeSpan.FromSeconds(5), MaxDelay = TimeSpan.FromSeconds(1) } };
        Assert.Throws<ArgumentOutOfRangeException>(() => new SSOJetManagementClient(new HttpClient(), delays));
        var scope = new SSOJetManagementOptions { ClientId = "c", ClientSecret = "s", Scope = " " };
        Assert.Throws<ArgumentException>(() => new SSOJetManagementClient(new HttpClient(), scope));
    }

    [Theory]
    [InlineData("http://localhost:8080/api/v1")]
    [InlineData("http://127.0.0.1/api/v1")]
    [InlineData("http://[::1]/api/v1")]
    public void Http_is_allowed_for_loopback(string baseUrl)
    {
        var options = new SSOJetManagementOptions { ClientId = "c", ClientSecret = "s", BaseUrl = new Uri(baseUrl) };
        Assert.NotNull(new SSOJetManagementClient(new HttpClient(), options));
    }

    [Fact]
    public void Options_ToString_redacts_the_secret()
    {
        var options = new SSOJetManagementOptions { ClientId = "c", ClientSecret = "super-secret-value" };
        Assert.DoesNotContain("super-secret-value", options.ToString());
        Assert.Contains("[REDACTED]", options.ToString());
        Assert.Contains("ClientSecret = ,", new SSOJetManagementOptions().ToString());
    }

    [Fact]
    public async Task User_agent_prefix_is_prepended()
    {
        var api = new FakeApi { Handler = _ => FakeApi.Json(HttpStatusCode.OK, """{"id":"u"}""") };
        var http = new HttpClient(api);
        var client = new SSOJetManagementClient(http, new SSOJetManagementOptions { ClientId = "c", ClientSecret = "s", BaseUrl = new Uri("https://api.test/api/v1/"), UserAgent = "myapp/1.0" });
        await client.Users.GetAsync("u", Ct);
        Assert.StartsWith("myapp/1.0 ssojet-dotnet/", api.ApiRequests.Single().UserAgent);
        Assert.Equal("/api/v1/users/u", api.ApiRequests.Single().Uri.AbsolutePath);
    }

    [Fact]
    public async Task AddSSOJetManagement_registers_a_factory_backed_singleton()
    {
        var api = new FakeApi { Handler = _ => FakeApi.Json(HttpStatusCode.OK, """{"id":"u"}""") };
        var services = new ServiceCollection();
        services.AddSSOJetManagement(o =>
        {
            o.ClientId = "cid";
            o.ClientSecret = "s";
            o.BaseUrl = new Uri("https://api.test/api/v1");
        }).ConfigurePrimaryHttpMessageHandler(() => api);
        using var sp = services.BuildServiceProvider();
        var client = sp.GetRequiredService<SSOJetManagementClient>();
        Assert.Same(client, sp.GetRequiredService<SSOJetManagementClient>());
        await client.Users.GetAsync("u", Ct);
        await client.Users.GetAsync("u", Ct);
        Assert.Equal(1, api.TokenRequests);
        Assert.Equal(2, api.ApiRequests.Count());
    }

    [Fact]
    public void Constructors_validate_arguments()
    {
        Assert.Throws<ArgumentNullException>(() => new SSOJetManagementClient((HttpClient)null!, new SSOJetManagementOptions()));
        Assert.Throws<ArgumentNullException>(() => new SSOJetManagementClient((IHttpClientFactory)null!, Microsoft.Extensions.Options.Options.Create(new SSOJetManagementOptions())));
        Assert.Throws<ArgumentNullException>(() => new SSOJetManagementClient(new HttpClient(), null!));
        Assert.Throws<ArgumentNullException>(() => new ServiceCollection().AddSSOJetManagement(null!));
    }

    [Fact]
    public void Exceptions_have_standard_constructors()
    {
        var inner = new InvalidOperationException();
        Assert.Same(inner, new SSOJetException("m", inner).InnerException);
        Assert.Equal("m", new SSOJetException("m").Message);
        Assert.NotNull(new SSOJetException());
        Assert.Equal("m", new SSOJetApiException("m").Message);
        Assert.Same(inner, new SSOJetApiException("m", inner).InnerException);
        Assert.NotNull(new SSOJetApiException());
        Assert.Throws<ArgumentNullException>(() => new SSOJetApiException((SSOJetApiError)null!));
        foreach (var e in new Exception[]
                 {
                     new SSOJetNotFoundException(), new SSOJetNotFoundException("m"), new SSOJetNotFoundException("m", inner),
                     new SSOJetRateLimitException(), new SSOJetRateLimitException("m"), new SSOJetRateLimitException("m", inner),
                     new SSOJetAuthenticationException(), new SSOJetAuthenticationException("m"), new SSOJetAuthenticationException("m", inner),
                     new SSOJetConflictException(), new SSOJetConflictException("m"), new SSOJetConflictException("m", inner),
                     new SSOJetValidationException(), new SSOJetValidationException("m"), new SSOJetValidationException("m", inner),
                     new SSOJetNetworkException(), new SSOJetNetworkException("m"), new SSOJetNetworkException("m", inner),
                 })
        {
            Assert.IsAssignableFrom<SSOJetException>(e);
        }
    }
}
