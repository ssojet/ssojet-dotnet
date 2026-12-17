using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace SSOJet.Management;

/// <summary>Sends Management API calls: token, query, retries, error mapping.</summary>
internal sealed class ManagementTransport
{
    internal const int MaxResponseBytes = 10 * 1024 * 1024;
    internal const int RateLimitedErrorCode = 1030;
    private const int MaxDescriptionLength = 512;
    private const string TokenPath = "/oauth2/token";

    private static readonly MediaTypeHeaderValue s_json = new("application/json");

    private readonly Func<HttpClient> _http;
    private readonly string _clientId;
    private readonly string _clientSecret;
    private readonly string _scope;
    private readonly string _base;
    private readonly int _maxRetries;
    private readonly TimeSpan _minDelay;
    private readonly TimeSpan _maxDelay;
    private readonly string _userAgent;
    private readonly TokenCache _tokens;

    public ManagementTransport(Func<HttpClient> http, SSOJetManagementOptions options, TimeProvider time)
    {
        options.Validate();
        _http = http;
        _clientId = options.ClientId;
        _clientSecret = options.ClientSecret;
        _scope = options.Scope;
        _base = options.BaseUrl.AbsoluteUri.TrimEnd('/');
        _maxRetries = options.Retry.MaxRetries;
        _minDelay = options.Retry.MinDelay;
        _maxDelay = options.Retry.MaxDelay;
        _userAgent = (string.IsNullOrWhiteSpace(options.UserAgent) ? string.Empty : options.UserAgent.Trim() + " ") +
                     "ssojet-dotnet/" + SdkInfo.Version;
        Time = time;
        _tokens = new TokenCache(time);
    }

    internal TimeProvider Time { get; }

    /// <summary>Waits between retries. Replaced in tests.</summary>
    internal Func<TimeSpan, CancellationToken, Task> Delay { get; set; } = static (d, ct) => Task.Delay(d, ct);

    public async Task<TResponse> SendAsync<TResponse>(
        HttpMethod method,
        string path,
        Query? query,
        byte[]? body,
        JsonTypeInfo<TResponse> responseType,
        CancellationToken cancellationToken)
    {
        var data = await SendCoreAsync(method, path, query, body, cancellationToken).ConfigureAwait(false);
        if (data.Length == 0)
        {
            throw new SSOJetException($"SSOJet API {method} {path}: empty response body.");
        }

        try
        {
            return JsonSerializer.Deserialize(data, responseType)
                   ?? throw new SSOJetException($"SSOJet API {method} {path}: empty response body.");
        }
        catch (JsonException ex)
        {
            throw new SSOJetException($"SSOJet API {method} {path}: could not decode the response.", ex);
        }
    }

    public async Task SendAsync(HttpMethod method, string path, Query? query, byte[]? body, CancellationToken cancellationToken) =>
        await SendCoreAsync(method, path, query, body, cancellationToken).ConfigureAwait(false);

    internal static byte[] Serialize<T>(T value, JsonTypeInfo<T> typeInfo) => JsonSerializer.SerializeToUtf8Bytes(value, typeInfo);

    private async Task<byte[]> SendCoreAsync(HttpMethod method, string path, Query? query, byte[]? body, CancellationToken cancellationToken)
    {
        var q = query ?? new Query();
        // Selects the project environment; must match the token's client.
        q.Set("client_id", _clientId);
        var target = new Uri(_base + path + "?" + q.Encode(), UriKind.Absolute);

        string? refused = null;
        var renewed = false;
        for (var attempt = 0; ; attempt++)
        {
            Exception error;
            try
            {
                var token = await _tokens.GetAsync(FetchTokenAsync, refused, cancellationToken).ConfigureAwait(false);
                refused = null;
                var (status, headers, data) = await SendOnceAsync(method, target, body, token, cancellationToken).ConfigureAwait(false);
                if ((int)status is >= 200 and <= 299)
                {
                    return data;
                }

                var apiError = ParseError(status, headers, data, method.Method, path);
                if (status == HttpStatusCode.Unauthorized && apiError.Error != SSOJetApiError.RateLimited && !renewed)
                {
                    // A token revoked or expired early: get a new one and try once more.
                    renewed = true;
                    refused = token;
                    attempt--;
                    continue;
                }

                error = SSOJetApiException.Create(apiError);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (SSOJetException ex)
            {
                error = ex;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
            {
                error = new SSOJetNetworkException($"SSOJet API {method} {path}: the request failed ({Describe(ex)}).", ex);
            }

            if (attempt >= _maxRetries || !IsRetryable(error, method))
            {
                throw error;
            }

            await Delay(Backoff(attempt, error), cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<(HttpStatusCode Status, HttpResponseHeaders Headers, byte[] Data)> SendOnceAsync(
        HttpMethod method, Uri target, byte[]? body, string token, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, target);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.TryAddWithoutValidation("User-Agent", _userAgent);
        if (body is not null)
        {
            request.Content = JsonBody(body);
        }

        using var response = await _http().SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        var data = await ReadLimitedAsync(response.Content, cancellationToken).ConfigureAwait(false);
        return (response.StatusCode, response.Headers, data);
    }

    private async Task<AccessToken> FetchTokenAsync(CancellationToken cancellationToken)
    {
        var payload = Serialize(
            new TokenRequest("client_credentials", _clientId, _clientSecret, _scope),
            ManagementJsonContext.Default.TokenRequest);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(_base + TokenPath, UriKind.Absolute))
        {
            Content = JsonBody(payload),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.TryAddWithoutValidation("User-Agent", _userAgent);

        HttpResponseMessage response;
        try
        {
            response = await _http().SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException ||
                                   (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new SSOJetNetworkException($"SSOJet API token request failed ({Describe(ex)}).", ex);
        }

        using (response)
        {
            var data = await ReadLimitedAsync(response.Content, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                throw SSOJetApiException.Create(ParseError(response.StatusCode, response.Headers, data, "POST", TokenPath));
            }

            TokenResponse? token;
            try
            {
                token = JsonSerializer.Deserialize(data, ManagementJsonContext.Default.TokenResponse);
            }
            catch (JsonException)
            {
                token = null;
            }

            if (token is null || string.IsNullOrEmpty(token.AccessToken))
            {
                throw new SSOJetException("SSOJet API token response has no access_token.");
            }

            var ttl = token.ExpiresIn is > 0 ? TimeSpan.FromSeconds(token.ExpiresIn.Value) : TimeSpan.FromHours(1);
            return new AccessToken(token.AccessToken, ttl);
        }
    }

    private static ByteArrayContent JsonBody(byte[] body)
    {
        var content = new ByteArrayContent(body);
        // SSOJet matches this header exactly: no charset parameter.
        content.Headers.ContentType = s_json;
        return content;
    }

    private static async Task<byte[]> ReadLimitedAsync(HttpContent content, CancellationToken cancellationToken)
    {
        var stream = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using (stream.ConfigureAwait(false))
        {
            using var buffer = new MemoryStream();
            var chunk = new byte[16 * 1024];
            int read;
            while ((read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
            {
                if (buffer.Length + read > MaxResponseBytes)
                {
                    throw new SSOJetException("SSOJet API response is larger than 10 MiB.");
                }

                buffer.Write(chunk, 0, read);
            }

            return buffer.ToArray();
        }
    }

    internal SSOJetApiError ParseError(HttpStatusCode status, HttpResponseHeaders headers, byte[] body, string method, string path)
    {
        string error = string.Empty;
        string? description = null;
        int? errorCode = null;
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.ValueKind == JsonValueKind.Object)
            {
                var root = doc.RootElement;
                if (root.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.String)
                {
                    error = e.GetString() ?? string.Empty;
                }

                if (root.TryGetProperty("error_description", out var d) && d.ValueKind == JsonValueKind.String)
                {
                    description = d.GetString();
                }

                if (string.IsNullOrEmpty(description) && root.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String)
                {
                    description = m.GetString();
                }

                if (root.TryGetProperty("error_code", out var c))
                {
                    if (c.ValueKind == JsonValueKind.Number && c.TryGetInt32(out var n))
                    {
                        errorCode = n;
                    }
                    else if (c.ValueKind == JsonValueKind.String &&
                             int.TryParse(c.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var s))
                    {
                        errorCode = s;
                    }
                }
            }
        }
        catch (JsonException)
        {
            var text = Encoding.UTF8.GetString(body).Trim();
            if (text.Length > 0 && !text.Contains((char)0xFFFD, StringComparison.Ordinal))
            {
                description = text;
            }
        }

        if (description is { Length: > MaxDescriptionLength })
        {
            description = description[..MaxDescriptionLength] + "...";
        }

        if (status == HttpStatusCode.TooManyRequests || errorCode == RateLimitedErrorCode)
        {
            error = SSOJetApiError.RateLimited;
        }
        else if (status == HttpStatusCode.Conflict && description is not null &&
                 description.Contains("last owner", StringComparison.OrdinalIgnoreCase))
        {
            error = SSOJetApiError.LastOwner;
        }
        else if (string.IsNullOrEmpty(error))
        {
            error = StatusText(status);
        }

        string? requestId = headers.TryGetValues("X-Request-Id", out var ids) ? ids.FirstOrDefault() : null;
        return new SSOJetApiError
        {
            StatusCode = status,
            Error = error,
            ErrorCode = errorCode,
            ErrorDescription = description,
            Method = method,
            Path = path,
            RequestId = requestId,
            RetryAfter = ParseRetryAfter(headers.RetryAfter, Time.GetUtcNow()),
        };
    }

    internal static TimeSpan? ParseRetryAfter(RetryConditionHeaderValue? value, DateTimeOffset now)
    {
        if (value?.Delta is { } delta)
        {
            return delta > TimeSpan.Zero ? delta : null;
        }

        if (value?.Date is { } date && date > now)
        {
            return date - now;
        }

        return null;
    }

    private static string StatusText(HttpStatusCode status)
    {
        var name = Enum.IsDefined(status) ? status.ToString() : "http_" + ((int)status).ToString(CultureInfo.InvariantCulture);
        var b = new StringBuilder();
        for (var i = 0; i < name.Length; i++)
        {
            var ch = name[i];
            if (char.IsUpper(ch) && i > 0)
            {
                b.Append('_');
            }

            b.Append(char.ToLowerInvariant(ch));
        }

        return b.ToString();
    }

    internal static bool IsIdempotent(HttpMethod method) =>
        method == HttpMethod.Get || method == HttpMethod.Head || method == HttpMethod.Put ||
        method == HttpMethod.Delete || method == HttpMethod.Options;

    internal static bool IsRetryable(Exception error, HttpMethod method)
    {
        if (error is SSOJetApiException api)
        {
            if (api.Error == SSOJetApiError.RateLimited)
            {
                return true; // the request was not processed
            }

            return api.StatusCode is HttpStatusCode.InternalServerError or HttpStatusCode.BadGateway or
                       HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout && IsIdempotent(method);
        }

        // Network failure: the request may or may not have arrived.
        return error is SSOJetNetworkException && IsIdempotent(method);
    }

    internal TimeSpan Backoff(int attempt, Exception error)
    {
        if (error is SSOJetApiException { RetryAfter: { } after })
        {
            return after > _maxDelay ? _maxDelay : after;
        }

        var ticks = _minDelay.Ticks * Math.Pow(2, Math.Min(attempt, 30));
        var d = ticks >= _maxDelay.Ticks ? _maxDelay : TimeSpan.FromTicks((long)ticks);
        // Equal jitter: half fixed, half random, so concurrent clients spread out.
        var half = d.Ticks / 2;
        return TimeSpan.FromTicks(half + Random.Shared.NextInt64(half + 1));
    }

    private static string Describe(Exception ex) => ex is TaskCanceledException ? "timed out" : ex.Message;
}
