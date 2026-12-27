using System.Security.Claims;
using Kaaranam.Evidence;
using Kaaranam.Hosting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Kaaranam.Collectors;

/// <summary>Passes every call on unchanged, and records the outcome.</summary>
internal sealed class AuthenticationCollector(IAuthenticationService inner) : IAuthenticationService, IEvidenceDecorator
{
    public async Task<AuthenticateResult> AuthenticateAsync(HttpContext context, string? scheme)
    {
        AuthenticateResult result = await inner.AuthenticateAsync(context, scheme);
        if (RequestState.From(context) is { } request)
        {
            await RecordAsync(request, context, scheme, result);
        }

        return result;
    }

    public async Task ChallengeAsync(HttpContext context, string? scheme, AuthenticationProperties? properties)
    {
        if (RequestState.From(context) is { } request)
        {
            string? defaultScheme = await GetDefaultSchemeAsync(request, context);
            request.Record("authentication", evidence => evidence.AddChallenge(defaultScheme));
        }

        await inner.ChallengeAsync(context, scheme, properties);
    }

    public Task ForbidAsync(HttpContext context, string? scheme, AuthenticationProperties? properties) =>
        inner.ForbidAsync(context, scheme, properties);

    public Task SignInAsync(HttpContext context, string? scheme, ClaimsPrincipal principal, AuthenticationProperties? properties) =>
        inner.SignInAsync(context, scheme, principal, properties);

    public Task SignOutAsync(HttpContext context, string? scheme, AuthenticationProperties? properties) =>
        inner.SignOutAsync(context, scheme, properties);

    private static async Task RecordAsync(RequestState request, HttpContext context, string? scheme, AuthenticateResult? result)
    {
        try
        {
            // The authentication middleware names the default scheme instead of passing null.
            string? defaultScheme = await GetDefaultSchemeAsync(request, context);
            string? name = scheme ?? defaultScheme;
            AuthenticationOutcome outcome =
                result is { Succeeded: true } ? AuthenticationOutcome.Succeeded :
                result?.Failure is not null ? AuthenticationOutcome.Failed :
                AuthenticationOutcome.NoResult;
            bool hasCookie = outcome == AuthenticationOutcome.NoResult && name is not null && await HasCookieAsync(context, name);

            request.Record("authentication", evidence => evidence.AddAuthentication(
                new AuthenticationFact(name, IsDefault: name == defaultScheme, outcome) { Failure = result?.Failure, HasCookie = hasCookie }));
        }
        catch (Exception exception)
        {
            request.Runtime.Errors.Report("authentication", exception);
        }
    }

    private static async Task<string?> GetDefaultSchemeAsync(RequestState request, HttpContext context)
    {
        try
        {
            return context.RequestServices.GetService<IAuthenticationSchemeProvider>() is { } provider
                ? (await provider.GetDefaultAuthenticateSchemeAsync())?.Name
                : null;
        }
        catch (Exception exception)
        {
            request.Runtime.Errors.Report("authentication", exception);
            return null;
        }
    }

    private static async Task<bool> HasCookieAsync(HttpContext context, string scheme)
    {
        if (context.Request.Headers.Cookie.Count == 0 ||
            context.RequestServices.GetService<IAuthenticationSchemeProvider>() is not { } provider ||
            (await provider.GetSchemeAsync(scheme))?.HandlerType is not { } handler ||
            !typeof(CookieAuthenticationHandler).IsAssignableFrom(handler))
        {
            return false;
        }

        string? cookie = context.RequestServices
            .GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(scheme).Cookie.Name;
        return cookie is not null && context.Request.Cookies.ContainsKey(cookie);
    }
}
