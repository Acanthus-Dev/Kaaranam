# Framework contracts

These are the ASP.NET Core signals Kaaranam relies on. Most are not a promised public API, so keep every string in one constants file and test it on each .NET release.

**How each was checked**

- **Tested**: an end-to-end test in this repository covers it on .NET 10.0.16 and .NET 11.0.1
- **Ran**: observed on .NET 10 with a prototype on 27 December 2026
- **Source**: read in the v10.0.0 and v11.0.0 source, not run

## Log events

| Category | Level | ID | Event name | Values to read | Checked |
| --- | --- | --- | --- | --- | --- |
| `Microsoft.AspNetCore.Http.RequestDelegateFactory` | Debug | 2 | `InvalidJsonRequestBody` | `ParameterType`, `ParameterName`; the exception has the JSON path | Tested |
| same | Debug | 3 | `ParameterBindingFailed` | `ParameterType`, `ParameterName`, `SourceValue` | Tested |
| same | Debug | 4 | `RequiredParameterNotProvided` | `ParameterType`, `ParameterName`, `Source` | Tested |
| same | Debug | 5 | `ImplicitBodyNotProvided` | `ParameterName` | Tested |
| same | Debug | 6 | `UnexpectedContentType` | `ContentType` | Tested |
| same | Debug | 7 | `UnexpectedNonFormContentType` | `ContentType` | Tested |
| same | Debug | 8 | `InvalidFormRequestBody` | `ParameterType`, `ParameterName` | Source |
| same | Debug | 9 | `InvalidAntiforgeryToken` | `ParameterType`, `ParameterName` | Tested |
| same | Debug | 10 | `FormDataMappingFailed` | `ParameterType`, `ParameterName` | Source |
| same | Debug | 11 | `UnexpectedRequestWithoutBody` | `ParameterType`, `ParameterName` | Tested |
| `Microsoft.AspNetCore.Mvc.Infrastructure.ObjectResultExecutor` | Warning | 2 | `NoFormatter` | Content types | Tested |
| `Microsoft.AspNetCore.RateLimiting.RateLimitingMiddleware` | Debug | 1 | `RequestRejectedLimitsExceeded` | None | Tested |
| `Microsoft.AspNetCore.Cors.Infrastructure.CorsMiddleware` | Information | 10 | `NoCorsPolicyFound` | None | Tested |
| `Microsoft.AspNetCore.HostFiltering.HostFilteringMiddleware` | Information | 6 | `NoAllowedHostMatched` | `Host` | Tested |
| same | Information | 3 | `RequestRejectedMissingHost` | `Protocol` | Tested |
| `Microsoft.AspNetCore.Http.RequestDelegateFactory` | Debug | 1 | `RequestBodyIOException` | The exception, which has the status for a body that is too large | Tested |
| `Microsoft.AspNetCore.Mvc.Formatters.SystemTextJsonInputFormatter` | Debug | 1 | `SystemTextJsonInputException` | None. MVC wraps the `JsonException`, so this event is the reliable sign | Tested |
| `Microsoft.AspNetCore.Diagnostics.DeveloperExceptionPageMiddleware` | Error | 1 | `UnhandledException` | The exception | Tested |
| `Microsoft.AspNetCore.Routing.EndpointMiddleware` | Information | 0 | `ExecutingEndpoint` | None. Shows that the endpoint ran | Tested |
| `Microsoft.AspNetCore.Routing.EndpointRoutingMiddleware` | Information | 4 | `ExecutingEndpoint` | None. The same, for endpoints that skip the middleware between | Source |
| `Microsoft.AspNetCore.Server.Kestrel.BadRequests` | Debug | 17 | `ConnectionBadRequest` | The exception. There is no `HttpContext` | Tested |
| `Microsoft.AspNetCore.Http.Timeouts.RequestTimeoutsMiddleware` | Warning | 1 | `TimeoutExceptionHandled` | None | Tested |
| `Microsoft.AspNetCore.Diagnostics.ExceptionHandlerMiddleware` | Debug | 4 | `RequestAborted` | None. Counts only with status 499 while the caller is still connected | Tested |

When an app uses the Minimal API source generator, the same binding events come from a category named after the generator type, `Microsoft.AspNetCore.Http.RequestDelegateGenerator.RequestDelegateGenerator`. **Tested**: the test project turns the generator on.

Listening to `ExecutingEndpoint` has one visible effect. If the app itself does not log routing at Information, a stack trace on the developer page has one more line: `EndpointMiddleware.Invoke`. **Tested**

Events 6 and 7 appear only when the request has a body and no `Content-Type`. A wrong type is stopped earlier, by routing's 415 endpoint.

Events 8 and 10 have no rule. A response with only one of them gets "No explanation available", or K500.99 for the exception form.

In Development, Minimal APIs throw a `BadHttpRequestException` in place of events 2 to 11. Its message has the same facts.

### Request timeouts

- The middleware logs the event, clears the response and then sets the status. **Ran**
- It does nothing while a debugger is attached. **Source**, both versions. A test must not run under a debugger.
- If `UseExceptionHandler()` is called after `UseRequestTimeouts()`, the exception handler sees the cancelled request first. It logs `RequestAborted` and sets 499, although the caller is still there. The timeout event is then missing. **Tested**
- When the caller really left, `HttpContext.RequestAborted` is still cancelled at the end of the request, and Kaaranam writes nothing (B7), **Tested**. After a timeout, the middleware has put the original token back. **Source**, both versions

## Diagnostic events

Not used. Subscribing to the `DiagnosticListener` changes the app's own log: `ControllerActionInvoker` then writes `ActionMethodExecuted` at Information. **Tested** on both versions. The log events and features on this page give the same facts.

Kestrel's `ConnectionBadRequest` is also logged for requests that reached the app, and again when Kestrel reads the rest of an unused body (`ConsumeAsync` in the stack). Both must be skipped.

## Signals for version 1.1

**Ran** here means on .NET 10, on Linux, with a throwaway version of the rules on 30 December 2026. The .NET 11 source has the same code for request timeouts, static files, HTTPS redirection and cookie events.

| Signal | Meaning | Checked |
| --- | --- | --- |
| Challenge, then a redirect | Cookie and OAuth schemes both use the authentication service, so the existing collector sees them | Ran |
| Forbidden, then a redirect | The cookie scheme's "access denied" page. The K403 rules work without a change | Ran |
| `Location` with `https` and the same host and path | HTTPS redirection, and `[RequireHttps]` | Ran |
| `X-Forwarded-Proto` still in the request, and the request is HTTP | No forwarded headers middleware handled it, or it does not trust the proxy | Ran |
| `DisableCookieRedirect()` | The endpoint returns 401, and K401.1 explains it. It affects cookie schemes only | Ran |
| `BadHttpRequestException` with 408 | Slow body: 408, or 500 with `UseExceptionHandler` on .NET 10, with K500.11 linked. For a Minimal API JSON body: 408 | Ran |
| `ConnectionBadRequest` with 408 or 505 | Slow headers, or an unknown HTTP version. There is no `HttpContext` | Ran |
| `Content-Range: bytes */<length>` on a 416 | Sent by static files and by `Results.File` | Ran |
| 412 from static files | No endpoint ran | Ran |
| `HttpRequestException.StatusCode` | Set by `EnsureSuccessStatusCode()`. `HttpRequestError` is then `Unknown` | Ran |
| `TaskCanceledException` around `TimeoutException`, "HttpClient.Timeout" | The client's timeout | Ran |
| `TimeoutException`, "ConnectTimeout" | The handler's connection timeout | Source |

.NET's `HttpClient` removes `Authorization` whenever it follows a redirect. **Source**, both versions

`[ApiController]` endpoints and Minimal APIs that return an object get 401 instead of a redirect. Minimal APIs that return a string, and MVC pages, are redirected, even when JSON was requested. **Ran**

## Items and features

| Signal | Meaning |
| --- | --- |
| `IExceptionHandlerFeature` | `Error`, `Endpoint` and `Path` from before the handler ran |
| `IStatusCodeReExecuteFeature` | `Endpoint` from before the status code page ran. It is removed again afterwards |
| `IAntiforgeryValidationFeature` | `IsValid` and `Error` |
| `IAcceptsMetadata` on an endpoint | Accepted content types |
| `Allow` response header | Allowed methods on a 405 |

## Built-in endpoints

These replace the app's endpoint, so its metadata must be looked up again by path.

| Display name | Meaning | Checked |
| --- | --- | --- |
| `405 HTTP Method Not Supported` | Path matched, method did not | Tested |
| `415 HTTP Unsupported Media Type` | Path matched, content type did not | Tested |
| `406 HTTP Unsupported Encoding` | Content encoding negotiation failed | Source |

## Authentication and authorization

- `AuthenticateResult.None` means no credentials were found. `Failure` means they were found and rejected. **Ran** with a stand-in scheme.
- A challenge result carries **no** `AuthorizationFailure`. Only a forbid result has the failed requirements. **Ran**
- When a policy names its own schemes, only those schemes are tried for the permission check. The default scheme has already been tried separately. **Ran**
- `WebApplication` adds `UseAuthentication` and `UseAuthorization` itself, when their services exist and the app has not added them. **Source**
- `[ApiController]` endpoints return 401 or 403 instead of a cookie login redirect. **Source**, both versions
- `JwtBearerOptions.IncludeErrorDetails` is `true` by default, so a failed token already gets a short reason in `WWW-Authenticate`. **Source**

## Token exceptions (`Kaaranam.JwtBearer`)

Match by type, most specific first. They come from `Microsoft.IdentityModel.Tokens`.

| Type | Rule | Values |
| --- | --- | --- |
| `SecurityTokenExpiredException` | K401.3 | `Expires` |
| `SecurityTokenNotYetValidException` | K401.3 | `NotBefore` |
| `SecurityTokenNoExpirationException`, `SecurityTokenInvalidLifetimeException` | K401.3 | Lifetime values |
| `SecurityTokenInvalidAudienceException` | K401.4 | `InvalidAudience`. **Tested**: it is empty in the current version, so the explanation names only the accepted audience |
| `SecurityTokenInvalidIssuerException` | K401.5 | `InvalidIssuer` |
| `SecurityTokenSignatureKeyNotFoundException`, `SecurityTokenInvalidSignatureException` | K401.6 | None |
| Message containing `IDX20803` | K401.7 | Address of the metadata |
| Message containing `IDX10204` or `IDX10500`, when the scheme has a `ConfigurationManager` | K401.7 | None. **Tested**: `JwtBearer` keeps the `IDX20803` failure to itself, and validation then fails because there is no issuer or key |

⚠️ Several `IDX105xx` signature messages include the token itself. Never output these messages without scrubbing them.

Several handlers may fail at once. The failure is then an `AggregateException`; check every inner exception.

## Exceptions behind a 500

| Match | Rule |
| --- | --- |
| `InvalidOperationException`, "Unable to resolve service for type '{0}' while attempting to activate '{1}'." | K500.1 |
| `InvalidOperationException`, "No service for type '{0}' has been registered." | K500.1 |
| `InvalidOperationException`, "Cannot consume {2} service '{0}' from {3} '{1}'." | K500.2 |
| `InvalidOperationException`, "Cannot resolve … from root provider" | K500.2 |
| `JsonException`, "A possible object cycle was detected" | K500.3 |
| Npgsql text "Cannot write DateTime with Kind=" anywhere in the exception chain | K500.4 |
| `InvalidOperationException`, "A second operation was started on this context instance" | K500.5 |
| `InvalidOperationException`, "contains authorization metadata, but a middleware was not found" (also CORS and anti-forgery) | K500.7 |
| `InvalidOperationException`, "No authenticationScheme was specified" | K500.8 |
| Type name `Microsoft.AspNetCore.Routing.Matching.AmbiguousMatchException` (internal type) | K500.9 |

.NET library messages can be localised. When the text does not match, fall back to K500.99.

## Differences between .NET 10 and .NET 11

| Behaviour | .NET 10 | .NET 11 |
| --- | --- | --- |
| `UseExceptionHandler` with `BadHttpRequestException` | Responds 500 (**Ran**) | Keeps the exception's status (**Tested**) |
| Minimal API JSON error, outside Development | Empty 400 (**Ran**) | Problem details, if that service is registered (**Tested**) |
| Endpoint filters after a binding failure | Do not run | Run, and can see the 400 |
| Automatic cross-site request protection | None | On by default for endpoints that require antiforgery validation |

### Validation in Minimal APIs

A failed validation sets status 400 and logs nothing. With `AddProblemDetails()` the errors can be read from the `HttpValidationProblemDetails`. Without it there is no trace, so K400.10 is Likely for endpoints with validated parameters. **Tested**

### .NET 11 cross-site protection

- It only marks the request as invalid. Reading the form later causes the 400.
- `IAntiforgeryValidationFeature.Error` has the internal type `CsrfValidationException`. Match it by type name.
- An origin is trusted when the CORS policy lists it **and** allows credentials. `AllowAnyOrigin` does not count.
- The automatic protection satisfies antiforgery metadata, so a missing `UseAntiforgery()` no longer causes K500.7. **Tested**
- An endpoint opts out with `DisableAntiforgery()`. The configuration key `DisableCsrfProtection` turns it off for the app.

## Other defaults worth knowing

- The rate limiter's `RejectionStatusCode` is 503, not 429. **Ran**
- Unhealthy health checks return 503. **Source**
- Request timeouts return 504 unless configured. **Source**
- `RouteHandlerOptions.ThrowOnBadRequest` is `true` in Development only. **Source**

## Source links

All at tag `v11.0.0` of [dotnet/aspnetcore](https://github.com/dotnet/aspnetcore/tree/v11.0.0):

- `src/Shared/RequestDelegateCreationMessages.cs`
- `src/Middleware/CORS/src/CORSLoggerExtensions.cs`
- `src/Middleware/Diagnostics/src/ExceptionHandler/ExceptionHandlerMiddlewareImpl.cs`
- `src/Security/Authorization/Policy/src/AuthorizationMiddlewareResultHandler.cs`
- `src/Security/Authentication/JwtBearer/src/JwtBearerHandler.cs`
- `src/Http/Routing/src/Matching/HttpMethodMatcherPolicy.cs`
- `src/DefaultBuilder/src/Internal/DefaultCsrfProtection.cs`
- `src/DefaultBuilder/src/WebApplicationBuilder.cs`
