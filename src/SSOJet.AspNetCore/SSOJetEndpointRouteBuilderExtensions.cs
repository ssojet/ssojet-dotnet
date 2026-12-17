using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SSOJet.AspNetCore;

namespace Microsoft.AspNetCore.Builder;

/// <summary>Maps the SSOJet login and logout endpoints.</summary>
public static class SSOJetEndpointRouteBuilderExtensions
{
    /// <summary>
    /// Maps <c>GET {prefix}/login?returnUrl=/path</c>, which starts sign-in, and
    /// <c>POST {prefix}/logout</c>, which ends the session. Logout requires an antiforgery token
    /// (render it with <c>@Html.AntiForgeryToken()</c>, the form tag helper or
    /// <c>&lt;AntiforgeryToken /&gt;</c>) and refuses cross-site requests. Both accept only
    /// same-origin relative return URLs (see <see cref="ReturnUrl.IsSafe"/>).
    /// </summary>
    public static RouteGroupBuilder MapSSOJetEndpoints(this IEndpointRouteBuilder endpoints, string prefix = "/auth")
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        var group = endpoints.MapGroup(prefix);
        group.MapGet("/login", Login).AllowAnonymous().WithName("SSOJetLogin");
        group.MapPost("/logout", Logout).AllowAnonymous().DisableAntiforgery().WithName("SSOJetLogout");
        return group;
    }

    private static Task Login(HttpContext context)
    {
        var returnUrl = ReturnUrl.OrDefault(context.Request.Query["returnUrl"].ToString());
        context.Response.Headers.CacheControl = "no-store";
        return context.ChallengeAsync(SSOJetDefaults.AuthenticationScheme, new AuthenticationProperties { RedirectUri = returnUrl });
    }

    private static async Task Logout(HttpContext context)
    {
        var result = await LogoutAsync(context).ConfigureAwait(false);
        await result.ExecuteAsync(context).ConfigureAwait(false);
    }

    private static async Task<IResult> LogoutAsync(HttpContext context)
    {
        context.Response.Headers.CacheControl = "no-store";
        if (IsCrossSite(context.Request))
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var antiforgery = context.RequestServices.GetRequiredService<IAntiforgery>();
        if (!await antiforgery.IsRequestValidAsync(context).ConfigureAwait(false))
        {
            return Results.BadRequest();
        }

        string? requested = null;
        if (context.Request.HasFormContentType)
        {
            var form = await context.Request.ReadFormAsync(context.RequestAborted).ConfigureAwait(false);
            requested = form["returnUrl"].ToString();
        }

        var returnUrl = ReturnUrl.OrDefault(requested);
        var options = context.RequestServices.GetRequiredService<IOptions<SSOJetOptions>>().Value;
        var properties = new AuthenticationProperties { RedirectUri = returnUrl };
        if (options.EndSessionEndpoint is not null)
        {
            // Ends the local session, then sends the browser to the end-session endpoint.
            return Results.SignOut(properties, [SSOJetDefaults.CookieScheme, SSOJetDefaults.AuthenticationScheme]);
        }

        await context.SignOutAsync(SSOJetDefaults.CookieScheme, properties).ConfigureAwait(false);
        return Results.Redirect(returnUrl);
    }

    /// <summary>Refuses requests a browser marks as cross-site, or whose Origin is another origin.</summary>
    private static bool IsCrossSite(HttpRequest request)
    {
        var fetchSite = request.Headers["Sec-Fetch-Site"].ToString();
        if (fetchSite is "cross-site")
        {
            return true;
        }

        var origin = request.Headers.Origin.ToString();
        if (string.IsNullOrEmpty(origin))
        {
            return false;
        }

        if (origin == "null")
        {
            return true;
        }

        return !Uri.TryCreate(origin, UriKind.Absolute, out var o) ||
               !string.Equals(o.Scheme, request.Scheme, StringComparison.OrdinalIgnoreCase) ||
               !string.Equals(o.Authority, request.Host.Value, StringComparison.OrdinalIgnoreCase);
    }
}
