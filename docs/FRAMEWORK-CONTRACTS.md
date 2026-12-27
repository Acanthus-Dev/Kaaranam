# Framework contracts

These are the ASP.NET Core signals Kaaranam relies on. Most are not a promised public API, so keep every string in one constants file and test it on each .NET release.

**How each was checked**

- **Ran**: observed on .NET 10 with a prototype on 27 December 2026
- **Source**: read in the v10.0.0 and v11.0.0 source, not run

## Log events

| Category | Level | ID | Event name | Values to read | Checked |
| --- | --- | --- | --- | --- | --- |
| `Microsoft.AspNetCore.Http.RequestDelegateFactory` | Debug | 2 | `InvalidJsonRequestBody` | `ParameterType`, `ParameterName`; the exception has the JSON path | Ran |
| same | Debug | 3 | `ParameterBindingFailed` | `ParameterType`, `ParameterName`, `SourceValue` | Ran |
| same | Debug | 4 | `RequiredParameterNotProvided` | `ParameterType`, `ParameterName`, `Source` | Source |
| same | Debug | 5 | `ImplicitBodyNotProvided` | `ParameterName` | Ran |
| same | Debug | 6 | `UnexpectedContentType` | `ContentType` | Source |
| same | Debug | 7 | `UnexpectedNonFormContentType` | `ContentType` | Source |
| same | Debug | 8 | `InvalidFormRequestBody` | `ParameterType`, `ParameterName` | Source |
| same | Debug | 9 | `InvalidAntiforgeryToken` | `ParameterType`, `ParameterName` | Source |
| same | Debug | 10 | `FormDataMappingFailed` | `ParameterType`, `ParameterName` | Source |
| same | Debug | 11 | `UnexpectedRequestWithoutBody` | `ParameterType`, `ParameterName` | Source |
| `Microsoft.AspNetCore.Mvc.Infrastructure.ObjectResultExecutor` | Warning | 2 | `NoFormatter` | Content types | Ran |
| `Microsoft.AspNetCore.RateLimiting.RateLimitingMiddleware` | Debug | 1 | `RequestRejectedLimitsExceeded` | None | Ran |
| `Microsoft.AspNetCore.Cors.Infrastructure.CorsMiddleware` | Information | 10 | `NoCorsPolicyFound` | None | Source |
| `Microsoft.AspNetCore.HostFiltering.HostFilteringMiddleware` | Information | 6 | `NoAllowedHostMatched` | `Host` | Source |
| same | Information | 3 | `RequestRejectedMissingHost` | `Protocol` | Source |
| `Microsoft.AspNetCore.HttpsPolicy.HttpsRedirectionMiddleware` | Debug | 1 | `RedirectingToHttps` | `redirect` | Source (v1.1) |

When an app uses the Minimal API source generator, the same binding events come from a category named after the generator type, `Microsoft.AspNetCore.Http.RequestDelegateGenerator.RequestDelegateGenerator`. Confirm the exact name with a test app that turns the generator on.

## Diagnostic events

| Event | Payload | Use | Checked |
| --- | --- | --- | --- |
| `Microsoft.AspNetCore.Diagnostics.UnhandledException` | `httpContext`, `exception` | Developer exception page | Ran (event seen) |
| `Microsoft.AspNetCore.Diagnostics.HandledException` | `httpContext`, `exception` | Exception handler, unless suppressed | Source |
| `Microsoft.AspNetCore.Server.Kestrel.BadRequest` | Feature collection with `IBadRequestExceptionFeature` | Requests rejected before the app; there is no `HttpContext` | Ran (event seen) |

## Items and features

| Signal | Meaning |
| --- | --- |
| `IExceptionHandlerFeature` | `Error`, `Endpoint` and `Path` from before the handler ran |
| `IAntiforgeryValidationFeature` | `IsValid` and `Error` |
| `IAcceptsMetadata` on an endpoint | Accepted content types |
| `Allow` response header | Allowed methods on a 405 |

## Built-in endpoints

These replace the app's endpoint, so its metadata must be looked up again by path.

| Display name | Meaning | Checked |
| --- | --- | --- |
| `405 HTTP Method Not Supported` | Path matched, method did not | Ran |
| `415 HTTP Unsupported Media Type` | Path matched, content type did not | Ran |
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
| `SecurityTokenInvalidAudienceException` | K401.4 | `InvalidAudience` |
| `SecurityTokenInvalidIssuerException` | K401.5 | `InvalidIssuer` |
| `SecurityTokenSignatureKeyNotFoundException`, `SecurityTokenInvalidSignatureException` | K401.6 | None |
| Message containing `IDX20803` | K401.7 | Address of the metadata |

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
| `UseExceptionHandler` with `BadHttpRequestException` | Responds 500 (**Ran**) | Keeps the exception's status (**Source**) |
| Minimal API JSON error, outside Development | Empty 400 (**Ran**) | Problem details, if that service is registered (**Source**) |
| Endpoint filters after a binding failure | Do not run | Run, and can see the 400 |
| Automatic cross-site request protection | None | On by default for endpoints that require antiforgery validation |

### .NET 11 cross-site protection

- It only marks the request as invalid. Reading the form later causes the 400.
- `IAntiforgeryValidationFeature.Error` has the internal type `CsrfValidationException`. Match it by type name.
- An origin is trusted when the CORS policy lists it **and** allows credentials. `AllowAnyOrigin` does not count.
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
