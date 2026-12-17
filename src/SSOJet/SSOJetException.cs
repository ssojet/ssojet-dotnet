using System.Globalization;
using System.Net;
using System.Text;

namespace SSOJet;

/// <summary>Base class of every exception thrown by the SSOJet SDK.</summary>
public class SSOJetException : Exception
{
    /// <summary>Creates an exception.</summary>
    public SSOJetException()
    {
    }

    /// <summary>Creates an exception with a message.</summary>
    public SSOJetException(string message)
        : base(message)
    {
    }

    /// <summary>Creates an exception with a message and its cause.</summary>
    public SSOJetException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// An error response from the SSOJet Management API. The message never contains the client
/// secret or an access token.
/// </summary>
public class SSOJetApiException : SSOJetException
{
    /// <summary>Creates an exception from a parsed error response.</summary>
    public SSOJetApiException(SSOJetApiError error)
        : base(Describe(error))
    {
        ArgumentNullException.ThrowIfNull(error);
        StatusCode = error.StatusCode;
        Error = error.Error;
        ErrorCode = error.ErrorCode;
        ErrorDescription = error.ErrorDescription;
        Method = error.Method;
        Path = error.Path;
        RequestId = error.RequestId;
        RetryAfter = error.RetryAfter;
    }

    /// <summary>Creates an exception. Prefer the constructor taking <see cref="SSOJetApiError"/>.</summary>
    public SSOJetApiException()
        : this(new SSOJetApiError())
    {
    }

    /// <summary>Creates an exception with a message only.</summary>
    public SSOJetApiException(string message)
        : base(message)
    {
        Error = string.Empty;
        Method = string.Empty;
        Path = string.Empty;
    }

    /// <summary>Creates an exception with a message and its cause.</summary>
    public SSOJetApiException(string message, Exception innerException)
        : base(message, innerException)
    {
        Error = string.Empty;
        Method = string.Empty;
        Path = string.Empty;
    }

    /// <summary>The HTTP status code.</summary>
    public HttpStatusCode StatusCode { get; }

    /// <summary>
    /// The API's error string, for example <c>invalid_request</c>; <c>rate_limited</c> for rate
    /// limits and <c>last_owner</c> when removing a tenant's last owner.
    /// </summary>
    public string Error { get; }

    /// <summary>SSOJet's numeric error code, when sent.</summary>
    public int? ErrorCode { get; }

    /// <summary>The API's explanation, when sent.</summary>
    public string? ErrorDescription { get; }

    /// <summary>The HTTP method of the request.</summary>
    public string Method { get; }

    /// <summary>The request path, without the query string.</summary>
    public string Path { get; }

    /// <summary>The <c>X-Request-Id</c> response header, when sent; quote it to SSOJet support.</summary>
    public string? RequestId { get; }

    /// <summary>The delay the server asked for with <c>Retry-After</c>, when it did.</summary>
    public TimeSpan? RetryAfter { get; }

    internal static SSOJetApiException Create(SSOJetApiError error) => error switch
    {
        { Error: SSOJetApiError.RateLimited } => new SSOJetRateLimitException(error),
        { StatusCode: HttpStatusCode.NotFound } => new SSOJetNotFoundException(error),
        { StatusCode: HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden } => new SSOJetAuthenticationException(error),
        { StatusCode: HttpStatusCode.Conflict } => new SSOJetConflictException(error),
        { StatusCode: HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity } => new SSOJetValidationException(error),
        _ => new SSOJetApiException(error),
    };

    private static string Describe(SSOJetApiError e)
    {
        if (e is null)
        {
            return "SSOJet API error";
        }

        var b = new StringBuilder();
        b.Append(CultureInfo.InvariantCulture, $"SSOJet API {e.Method} {e.Path}: HTTP {(int)e.StatusCode}");
        if (!string.IsNullOrEmpty(e.Error))
        {
            b.Append(' ').Append(e.Error);
        }

        if (!string.IsNullOrEmpty(e.ErrorDescription) && e.ErrorDescription != e.Error)
        {
            b.Append(": ").Append(e.ErrorDescription);
        }

        if (!string.IsNullOrEmpty(e.RequestId))
        {
            b.Append(" (request ").Append(e.RequestId).Append(')');
        }

        return b.ToString();
    }
}

/// <summary>The fields of an SSOJet API error response.</summary>
public sealed record SSOJetApiError
{
    /// <summary>The <see cref="Error"/> value of a rate-limit response.</summary>
    public const string RateLimited = "rate_limited";

    /// <summary>The <see cref="Error"/> value when removing a tenant's last owner.</summary>
    public const string LastOwner = "last_owner";

    /// <summary>The HTTP status code.</summary>
    public HttpStatusCode StatusCode { get; init; }

    /// <summary>The API's error string.</summary>
    public string Error { get; init; } = string.Empty;

    /// <summary>SSOJet's numeric error code.</summary>
    public int? ErrorCode { get; init; }

    /// <summary>The API's explanation.</summary>
    public string? ErrorDescription { get; init; }

    /// <summary>The HTTP method.</summary>
    public string Method { get; init; } = string.Empty;

    /// <summary>The request path, without the query string.</summary>
    public string Path { get; init; } = string.Empty;

    /// <summary>The <c>X-Request-Id</c> response header.</summary>
    public string? RequestId { get; init; }

    /// <summary>The delay asked for with <c>Retry-After</c>.</summary>
    public TimeSpan? RetryAfter { get; init; }
}

/// <summary>HTTP 404: the resource does not exist.</summary>
public sealed class SSOJetNotFoundException : SSOJetApiException
{
    /// <summary>Creates the exception.</summary>
    public SSOJetNotFoundException(SSOJetApiError error)
        : base(error)
    {
    }

    /// <summary>Creates the exception.</summary>
    public SSOJetNotFoundException()
    {
    }

    /// <summary>Creates the exception.</summary>
    public SSOJetNotFoundException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception.</summary>
    public SSOJetNotFoundException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// The request was rate-limited: HTTP 429, or HTTP 401 with SSOJet error code 1030. Thrown when
/// retries are off or were exhausted.
/// </summary>
public sealed class SSOJetRateLimitException : SSOJetApiException
{
    /// <summary>Creates the exception.</summary>
    public SSOJetRateLimitException(SSOJetApiError error)
        : base(error)
    {
    }

    /// <summary>Creates the exception.</summary>
    public SSOJetRateLimitException()
    {
    }

    /// <summary>Creates the exception.</summary>
    public SSOJetRateLimitException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception.</summary>
    public SSOJetRateLimitException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>HTTP 401 or 403: the credentials were refused or lack the permission.</summary>
public sealed class SSOJetAuthenticationException : SSOJetApiException
{
    /// <summary>Creates the exception.</summary>
    public SSOJetAuthenticationException(SSOJetApiError error)
        : base(error)
    {
    }

    /// <summary>Creates the exception.</summary>
    public SSOJetAuthenticationException()
    {
    }

    /// <summary>Creates the exception.</summary>
    public SSOJetAuthenticationException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception.</summary>
    public SSOJetAuthenticationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>HTTP 409: the request conflicts with the current state (see <see cref="SSOJetApiError.LastOwner"/>).</summary>
public sealed class SSOJetConflictException : SSOJetApiException
{
    /// <summary>Creates the exception.</summary>
    public SSOJetConflictException(SSOJetApiError error)
        : base(error)
    {
    }

    /// <summary>Creates the exception.</summary>
    public SSOJetConflictException()
    {
    }

    /// <summary>Creates the exception.</summary>
    public SSOJetConflictException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception.</summary>
    public SSOJetConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>HTTP 400 or 422: the request was refused as invalid.</summary>
public sealed class SSOJetValidationException : SSOJetApiException
{
    /// <summary>Creates the exception.</summary>
    public SSOJetValidationException(SSOJetApiError error)
        : base(error)
    {
    }

    /// <summary>Creates the exception.</summary>
    public SSOJetValidationException()
    {
    }

    /// <summary>Creates the exception.</summary>
    public SSOJetValidationException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception.</summary>
    public SSOJetValidationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>The request did not complete: a connection failure or a timeout.</summary>
public sealed class SSOJetNetworkException : SSOJetException
{
    /// <summary>Creates the exception.</summary>
    public SSOJetNetworkException()
    {
    }

    /// <summary>Creates the exception.</summary>
    public SSOJetNetworkException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception.</summary>
    public SSOJetNetworkException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
