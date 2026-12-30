# Rules

Each rule is one class with a permanent ID. This file is the source of truth for matching, confidence and wording.

## How to read this file

- **Match** is every condition that must be true.
- **C** is confidence: `C` Certain, `L` Likely, `H` Hint.
- **Ver** is the first release that includes the rule.
- The pages in `rules/` are for users. If the wording of a rule changes, copy its output into its page again, from a real run in Development and in Production.
- Placeholders carry a masking class, such as `{audience:C}`. The classes are defined in `OUTPUT-AND-MASKING.md`:
  `N` safe name, `I` submitted input, `P` personal, `C` configuration, `X` exception text.
- "Endpoint ran" means an app endpoint was matched and no earlier producer rejected the request.

`BadHttpRequestException` is matched on its own `StatusCode`, even when the response says 500. See K500.11.

## 400 Bad Request

| ID | Match | C | Ver | Why | Fix |
| --- | --- | --- | --- | --- | --- |
| K400.1 | `ParameterBindingFailed` | C | 0.1 | Parameter `{name:N}` expects `{type:N}`, but got `{value:I}` | Send a valid `{type:N}`, or change the parameter type |
| K400.2 | `RequiredParameterNotProvided` | C | 0.1 | Required parameter `{name:N}` was not sent in the `{source:N}` | Send it, or make the parameter nullable |
| K400.3 | `InvalidJsonRequestBody`; or the `SystemTextJsonInputException` log event in MVC | C | 0.1 | The JSON body is invalid at `{path:N}` | Correct that field's type or the JSON syntax |
| K400.4 | `ImplicitBodyNotProvided`, `UnexpectedRequestWithoutBody`, or an MVC model error for an empty body | C | 0.1 | No request body was sent for `{name:N}` | Send a body with `Content-Type: application/json`. If `{name:N}` is a service, register it |
| K400.5 | MVC result with invalid model state and no `JsonException`; or `HttpValidationProblemDetails` from Minimal API validation | C | 0.1 | Validation failed for: `{fields:N}` | List each field with its message |
| K400.6 | `InvalidAntiforgeryToken`, `IAntiforgeryValidationFailedResult`, or antiforgery feature `IsValid = false` with an error other than K400.7's | C | 0.1 | The antiforgery token is missing or invalid | Send the token. For APIs that use bearer tokens, call `DisableAntiforgery()` |
| K400.7 | Antiforgery feature `IsValid = false` and the error's type name is `CsrfValidationException` | C | 1.0 | .NET 11 blocked this form post because it came from another site: `{origin:C}` | Add the origin to a CORS policy that also allows credentials, or call `DisableAntiforgery()` if the endpoint does not use cookies |
| K400.8 | `NoAllowedHostMatched` or `RequestRejectedMissingHost` | C | 1.0 | Host `{host:I}` is not in `AllowedHosts` | Add it to `AllowedHosts` |
| K400.9 | Kestrel `ConnectionBadRequest` event with status 400 | C | 1.0 | The server rejected a malformed request: `{reason:X}` | Check the client or proxy. If it is a TLS error, use the `https` address |
| K400.10 | Status 400, endpoint ran, and no other 400 rule matched | C | 0.1 | `{endpoint:N}` returned 400 itself | Look in that handler |

K400.10 is Likely when the endpoint has Minimal API parameters with validation, because a failed validation leaves no trace without `AddProblemDetails()`.

## 401 Unauthorized

| ID | Match | C | Ver | Why | Fix |
| --- | --- | --- | --- | --- | --- |
| K401.1 | Challenged; every scheme tried gave no result; no `Authorization` header and no authentication cookie | C | 0.1 | No credentials were sent | Send `Authorization: Bearer <token>`, or sign in first |
| K401.2 | Challenged; no result; `Authorization` header present | L | 0.1 | An `Authorization` header was sent, but scheme `{scheme:N}` did not read it | Check that it starts with `Bearer ` and has a token after it |
| K401.3 | Token lifetime exception | C | 1.0 | The token expired at `{time:N}`, or is not valid yet | Get a new token. If the time looks right, check the server clock |
| K401.4 | Invalid audience exception | C | 1.0 | The token is for `{actual:C}`; this app accepts `{expected:C}` | Request a token for this API, or correct `ValidAudience` |
| K401.5 | Invalid issuer exception | C | 1.0 | The token was issued by `{actual:C}`; this app accepts `{expected:C}` | Correct `Authority` or `ValidIssuer` |
| K401.6 | Signature exception | C | 1.0 | The token's signature could not be verified | Check that `Authority` or the signing key matches the issuer |
| K401.7 | Identity provider settings could not be loaded | L | 1.0 | The app could not load the identity provider's settings | Check the authority address and the server's network access |
| K401.8 | Challenged; default scheme succeeded; the policy's own schemes gave no result | C | 0.1 | You are signed in with `{default:N}`, but this endpoint accepts only `{required:N}` | Use the right scheme on the endpoint, or send that credential |
| K401.9 | Challenged, and the default scheme was never tried before the permission check | L | 0.1 | Permission was checked before sign-in ran | Call `UseAuthentication()` before `UseAuthorization()` |
| K401.10 | Status 401, endpoint ran, no challenge | C | 0.1 | `{endpoint:N}` returned 401 itself | Look in that handler |
| K401.11 | Challenged; a scheme failed with an exception that no more specific rule explains | C | 0.1 | Scheme `{scheme:N}` rejected the credentials: `{message:X}` | For JWT, add `Acanthus.Kaaranam.JwtBearer` for a full explanation |

K401.11 is a fallback, so K401.3 to K401.7 replace it when the JWT package is installed. K401.7 also replaces K401.5 and K401.6, because without the provider's settings those checks always fail.

## 403 Forbidden

| ID | Match | C | Ver | Why | Fix |
| --- | --- | --- | --- | --- | --- |
| K403.1 | A failed `RolesAuthorizationRequirement`, and K403.3 does not match | C | 0.1 | This needs one of these roles: `{roles:C}` | Give the user a role, or change the policy |
| K403.2 | A failed `ClaimsAuthorizationRequirement` | C | 0.1 | This needs claim `{type:C}`, with one of: `{values:C}` | Add the claim to the token, or change the policy |
| K403.3 | A failed role requirement, and the user has a claim named `role`, `roles` or the standard role URI with an accepted value | L | 0.1 | The user has the role in claim `{claim:C}`, but the app reads roles from `{roleType:C}` | Set `RoleClaimType` to `{claim:C}` |
| K403.4 | Any other failed requirement, or an explicit fail | C | 0.1 | Requirement `{requirement:N}` was not met: `{reasons:X}` | Look in its handler. Suggest `context.Fail(reason)` when there is no reason |
| K403.5 | MVC result 403 on an HTTP request to an action with `RequireHttpsAttribute` | L | 1.0 | This action accepts HTTPS only | Call the `https` address |
| K403.6 | Status 403, WebSocket request with an `Origin`, no endpoint ran | L | 1.0 | WebSocket origin `{origin:C}` is not allowed | Add it to `WebSocketOptions.AllowedOrigins` |
| K403.7 | Status 403, endpoint ran, no forbid recorded | C | 0.1 | `{endpoint:N}` returned 403 itself | Look in that handler |

If several requirements failed, explain the first and list the rest.

## 404 Not Found

| ID | Match | C | Ver | Why | Fix |
| --- | --- | --- | --- | --- | --- |
| K404.1 | No endpoint, and no other 404 rule matched | C | 0.1 | No route matches `{method:N} {path:I}` | Suggest up to three close routes. If none accepts the method, say so |
| K404.2 | No endpoint, but a route matches when its constraints are ignored | C | 0.1 | `{path:I}` fits `{route:N}`, but `{value:I}` does not meet `{constraint:N}` | Send a valid value, or change the constraint |
| K404.3 | Endpoint ran and returned 404 | C | 0.1 | The route is correct. `{endpoint:N}` returned 404, so the item was probably not found | Check the ID and the data |
| K404.4 | No endpoint, and the last path segment has a file extension | L | 0.1 | No static file was found at `{path:I}` | Check `wwwroot`, the letter case and `UseStaticFiles()` |

- For K404.2, `Microsoft.AspNetCore.Routing.Template.TemplateMatcher` matches a route without its constraints. Report the constraint that rejects the value.
- For K404.1, compare fixed path segments by edit distance. Suggest nothing if no route is close. The closest route comes first; at the same distance, routes that accept the request's method come first.
- An endpoint missing after an exception is not a 404 match. Read `ARCHITECTURE.md`, "Traps found by testing".

## 405, 406, 413 and 415

| ID | Match | C | Ver | Why | Fix |
| --- | --- | --- | --- | --- | --- |
| K405.1 | Built-in 405 endpoint, not a preflight | C | 1.0 | `{path:I}` exists, but not for `{method:N}`. Allowed: `{allowed:N}` | Use an allowed method |
| K405.2 | Status 405 on `OPTIONS` with `Access-Control-Request-Method`, and no CORS evidence | C | 1.0 | A browser's CORS check reached routing because no CORS handling ran | Add `UseCors()` after routing and before authorization |
| K406.1 | `NoFormatter` | C | 1.0 | The app cannot produce `{accept:I}` | Request `application/json`, or add a formatter |
| K413.1 | `BadHttpRequestException` with status 413, 414 or 431 | C | 1.0 | The request is larger than the server allows: `{reason:X}` | Name the setting: `MaxRequestBodySize`, `MaxRequestLineSize` or `MaxRequestHeadersTotalSize` |
| K415.1 | Built-in 415 endpoint, `UnexpectedContentType`, `UnexpectedNonFormContentType`, or MVC `UnsupportedMediaTypeResult` | C | 1.0 | `Content-Type` was `{sent}`; this endpoint accepts `{accepted:N}` | Send an accepted type |

- For K415.1, `{sent}` is class `C` if it is a well-known media type, such as `text/plain`, and is then shown without parameters. Anything else is class `I`, because the caller controls the header.

## CORS, any status

| ID | Match | C | Ver | Why | Fix |
| --- | --- | --- | --- | --- | --- |
| KCORS.1 | CORS evaluated and the origin is not allowed | C | 0.1 | Origin `{origin:C}` is not in the CORS policy, so the browser blocks the response | Add that exact origin, with scheme and port and no trailing slash |
| KCORS.2 | Preflight, origin allowed, but the requested method or a requested header is not in the policy | C | 0.1 | The policy does not allow `{item:N}` | Add it with `WithMethods` or `WithHeaders` |
| KCORS.3 | `Origin` differs from the request's own scheme and host, CORS was never evaluated, and status is 400 or higher | L | 0.1 | The browser will report a CORS error, but the real problem is the main explanation above | Fix that first. Then place `UseCors()` before the middleware that rejected the request |
| KCORS.4 | `NoCorsPolicyFound` | C | 0.1 | CORS ran, but no policy was found | Add a default policy, or correct the policy name |

KCORS.1 and KCORS.3 ignore same-origin requests: the origin has the same host as the request, or the browser sent `Sec-Fetch-Site: same-origin`.

KCORS.3 is always a linked cause, never the main one. Behind a proxy the app may see a different scheme or host, which is why it is only Likely.

## 429 and 503

| ID | Match | C | Ver | Why | Fix |
| --- | --- | --- | --- | --- | --- |
| K503.1 | `RequestRejectedLimitsExceeded`, with any status | C | 1.0 | The app's rate limit was reached. This is not an outage | Wait and retry, or raise the limit. If the status is 503, set `RejectionStatusCode` to 429 |
| K503.2 | Status 503 from a health check endpoint | L | 1.0 | A health check reported Unhealthy | Look at the health check results |

## 500 Internal Server Error

Look through wrapped exceptions (`InnerException` and `AggregateException`) to the root cause. Message texts are in `FRAMEWORK-CONTRACTS.md`.

| ID | Match | C | Ver | Why | Fix |
| --- | --- | --- | --- | --- | --- |
| K500.1 | Service not registered | C | 1.0 | `{service:N}` is not registered; it is needed by `{consumer:N}` | `builder.Services.AddScoped<{service:N}, …>()` |
| K500.2 | Scoped service used by a singleton or resolved from the root | C | 1.0 | Scoped service `{service:N}` is used where only a singleton can live | Use `IServiceScopeFactory`, or change the lifetime |
| K500.3 | JSON object cycle | C | 1.0 | The returned object refers back to itself | Return a DTO, or set `ReferenceHandler.IgnoreCycles` |
| K500.4 | PostgreSQL rejects a non-UTC date | C | 1.0 | PostgreSQL `timestamptz` accepts only UTC dates | Use `DateTime.UtcNow`, or convert with `ToUniversalTime()` |
| K500.5 | One `DbContext` used twice at once | C | 1.0 | Two operations ran on the same `DbContext` together | Await each call, or use `IDbContextFactory` |
| K500.6 | Root exception derives from `DbException`, or is a socket, I/O or timeout error inside one | L | 1.0 | The database call failed: `{message:X}` | Check the server, the connection and the query |
| K500.7 | Middleware missing for endpoint metadata | C | 1.0 | `{endpoint:N}` needs `{middleware:N}`, which is not in the pipeline | Add that line, between routing and endpoints |
| K500.8 | No default scheme | C | 1.0 | No default authentication scheme is set | `AddAuthentication("<scheme>")` |
| K500.9 | Two routes match | C | 1.0 | More than one route matches: `{routes:N}` | Change one route or its method |
| K500.10 | Root is `NullReferenceException` or `ArgumentNullException` | L | 1.0 | A null value was used in `{frame:N}` | Check that line |
| K500.11 | Status 500 and the exception is `BadHttpRequestException` with a 4xx status | C | 0.1 | This is a client error (`{status:N}`), reported as 500 by the .NET 10 exception handler | Set `ExceptionHandlerOptions.StatusCodeSelector` |
| K500.99 | Any other exception | C | 0.1 | `{exceptionType:N}`: `{message:X}` | Show the first line of the app's own code |

- K500.1 to K500.5, K500.7 and K500.8 match message text but are Certain, because the exception type and full framework wording together identify one cause. This is the exception allowed by `CLAUDE.md`.
- K500.11 is a linked cause. The main explanation is the matching 400, 413 or 415 rule.

## Any other status

| ID | Match | C | Ver | Why | Fix |
| --- | --- | --- | --- | --- | --- |
| KAPP.1 | Status 400 or higher with no rule of its own, endpoint ran | C | 0.1 | `{endpoint:N}` returned `{status:N}` itself | Look in that handler |

## Version 1.0.0-rc.2

One rule moves forward from 1.1, because without it `1.0.0-rc.1` gives a wrong explanation. See T40 in `TASKS.md`.

| ID | Match | C | Ver | Why | Fix |
| --- | --- | --- | --- | --- | --- |
| K504.1 | `TimeoutExceptionHandled`, with any status; or status 499, `RequestAborted` from the exception handler, and the caller is still connected | C | 1.0 | The app's own request timeout stopped `{endpoint:N}` before it was finished | Find out what is slow there. If it needs longer, give this endpoint more time with `WithRequestTimeout` or `[RequestTimeout]` |

- The status of a request timeout is 504 by default, but a policy can change it. Match the event, not the status.
- In the 499 case the rule is Likely, and its fix is another one: "Call `UseExceptionHandler()` before `UseRequestTimeouts()`. Otherwise the timeout is reported as if the caller had left".
- If there is no endpoint, write "the request".

## Version 1.1

Do not build these before `1.0.0`. Their tasks start at T43 in `TASKS.md`. When a rule is built, its row stays here and its label stays `1.1`.

### Redirects

These rules look at status 301, 302, 303, 307 and 308 only. If none matches, there is no output: a redirect is not an error.

"API call" means that `Accept` does not list `text/html`, and at least one of these is true:

- An `Authorization` header was sent
- `Accept` or `Content-Type` is a JSON type
- `Sec-Fetch-Dest` is `empty`, which browsers send for `fetch` and `XMLHttpRequest`, and `Sec-Purpose` does not contain `prefetch`

| ID | Match | C | Ver | Why | Fix |
| --- | --- | --- | --- | --- | --- |
| K302.1 | Redirect, challenged, API call, and K300.3 does not match | C | 1.1 | This API call was sent to a sign-in page, because the caller is not signed in | If the page is in this app: add `DisableCookieRedirect()` to the endpoint, so that it returns 401. If it is on another host: use a token scheme for this endpoint |
| K302.2 | Redirect, forbidden, API call | C | 1.1 | This API call was sent to an "access denied" page, because the caller lacks a permission | Add `DisableCookieRedirect()` to the endpoint, so that it returns 403 |
| K307.1 | HTTPS redirect, with an `Authorization` header or a request body, not a preflight, and K300.2 does not match | C | 1.1 | The request came over HTTP, so `{sent:N}` was sent unencrypted before the redirect to HTTPS | Call the `https` address directly |
| K307.2 | HTTPS redirect of a CORS preflight, and K300.2 does not match | C | 1.1 | The browser's CORS check was redirected to HTTPS. Browsers do not follow a redirect there, so they block the call | Use the `https` address in the calling site |
| K300.1 | GET or HEAD, `Location` is the request's own address, no `Set-Cookie` in the response, not challenged | L | 1.1 | `{path:I}` redirects to itself, so the caller repeats it until it gives up | Check the condition for this redirect in `{endpoint:N}` |
| K300.2 | HTTPS redirect, and the first value of `X-Forwarded-Proto` is `https` | L | 1.1 | The caller already used HTTPS, but a proxy passed the request on as HTTP. The app redirects it to HTTPS again and again | Call `UseForwardedHeaders()` first in the pipeline, turn on `XForwardedProto`, and list the proxy in `KnownProxies` or `KnownIPNetworks` |
| K300.3 | Redirect, challenged, and `Location` has the request's own host and path | C | 1.1 | The sign-in page itself requires signing in, so the browser never reaches it | Allow anonymous access to that page |

- **HTTPS redirect** means: the request is HTTP, and `Location` is an `https` address with the same host, path and query. The port may differ. This also covers `[RequireHttps]` and the rewriting middleware, so no log event is needed.
- **Own address** means the same scheme, host, port, path and query, compared with upper and lower case. An app that redirects `/Orders` to `/orders` is not a loop. Use the path from before the app could rewrite it.
- K300.1 is silent if the response sets a cookie. "Set a cookie, then load the page again" is a normal pattern, such as for choosing a language.
- K300.2 must exclude K307.1 and K307.2 by its match. Confidence is compared before specificity, so a Certain K307.1 would otherwise hide a Likely K300.2.
- K302.1 and K302.2 link the reason: the best matching K401 or K403 rule, such as K401.2 for a token that no scheme read. Those rules need no change.
- `{sent}` is "the `Authorization` header", "the body", or both. For the header, add: "Many clients drop it when they follow the redirect". For a body with status 301 or 302, add: "Many clients then repeat the request as GET, without the body".
- These rules find loops of one step only. A loop over two or more addresses needs facts from earlier requests, and Kaaranam keeps none (Q4).
- **Known gap**: a client that sends no such sign, such as `HttpClient` without any header, is not seen as an API call. Kaaranam stays silent rather than guess.
- **Never output `Location`**, in the text or in the evidence. It can contain return addresses and the `state` value of a sign-in.

### 408, 412, 416 and 505

| ID | Match | C | Ver | Why | Fix |
| --- | --- | --- | --- | --- | --- |
| K408.1 | `BadHttpRequestException` with status 408, also when the server rejected the request | C | 1.1 | The caller sent the request too slowly: `{reason:X}` | Check the caller's connection. If slow callers are normal, change `MinRequestBodyDataRate` or `RequestHeadersTimeout` |
| K412.1 | Status 412, and the request has `If-Match`, `If-Unmodified-Since` or `If-None-Match` | C | 1.1 | The condition in `{header:N}` was not met, so the item is no longer in the state the caller expected | Load the item again, and repeat the request with its new `ETag` or date |
| K416.1 | Status 416, the request has `Range`, and the response has `Content-Range` | C | 1.1 | The caller asked for `{range:I}`, but the content has only `{length:N}` bytes | Ask for a range inside that length, or leave `Range` out |
| K505.1 | The server rejected the request with status 505 | C | 1.1 | The request used an HTTP version that this server does not know: `{reason:X}` | Check the client or proxy that sent it |

- K412.1 is Likely if the endpoint ran, because the app may return 412 for a reason of its own.
- An app that returns 408, 412 or 416 without these signs still gets KAPP.1.
- `{length}` is the number after the last `/` in `Content-Range`. Use it only if it is a number.

### Calls to other services

A short explanation. The package in `outgoing/` gives the full one later.

| ID | Match | C | Ver | Why | Fix |
| --- | --- | --- | --- | --- | --- |
| K502.1 | `HttpRequestException` in the exception chain, whatever the status | C | 1.1 | A call to another service failed: `{failure:N}` | See the table below |
| K504.2 | In the exception chain: an `OperationCanceledException` around a `TimeoutException`, whose text names `HttpClient.Timeout`; or a `TimeoutException` that names `ConnectTimeout` | C | 1.1 | A call to another service took longer than the client's `{setting:N}` | Find out why the service is slow. Then set the timeout for this client only |

| `{failure}` for K502.1 | When | Fix |
| --- | --- | --- |
| it answered `{status:N}` | `StatusCode` is set | Look in the log of that service |
| its name was not found | `NameResolutionError` | Check the address in this environment's settings |
| it could not be reached | `ConnectionError` | Check that the service runs, and check its address and port |
| no secure connection was possible | `SecureConnectionError` | Check its certificate |
| `{message:X}` | Anything else | Look at the first line of the app's own code |

- Check `StatusCode` first. `EnsureSuccessStatusCode()` sets it, and `HttpRequestError` is then `Unknown`.
- The exception's message can name the host. Show it as evidence with class `X`.
- **Never suggest turning off certificate checks** (R7).
- Both rules come before K500.99. A failed database call stays K500.6: K502.1 needs an `HttpRequestException`.
- They need an exception that the endpoint did not catch. If the endpoint catches it and returns 502 itself, there is no trace of it, and KAPP.1 is correct. If an exception handler turns it into 502 or 504, they match.

## Planned for later releases

Do not build these yet. The IDs are reserved.

| ID | Cause | Ver |
| --- | --- | --- |
| K200.1, K201.1, K204.1 | Empty 200, 201 without `Location`, null turned into 204 | 1.2 |

## IDs that are not used

| ID | Reason |
| --- | --- |
| K499.1 | Dropped before it was built (D24). Never use it for anything else |
| K3xx.1 | A placeholder that was never a valid ID. The loop rules are K300.1 to K300.3 |

## Code samples

A rule has a sample when the fix is code. Keep it to five lines or fewer, valid for both target frameworks, and free of the app's own values. Rules that need one in v1.0: K400.2, K400.7, K401.4, K401.5, K401.8, K401.9, K403.1, K403.2, K403.3, KCORS.1, KCORS.2, K405.2, K503.1, K500.1 to K500.5, K500.7, K500.8 and K500.11. Rules that need one after that: K504.1, K302.1, K302.2, K300.2 and K300.3.
