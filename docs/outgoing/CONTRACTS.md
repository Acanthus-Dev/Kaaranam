# Outgoing calls: framework contracts

The signals this package relies on. Keep every text in the existing `FrameworkContracts` file.

- **Ran**: seen on .NET 10 in a scratch app on 27 December 2026, on Linux
- **Source**: read in the v10.0.0 and v11.0.0 source, not run

Nothing has been run on .NET 11 or on Windows yet. Some inner exceptions come from the operating system and differ there.

## `HttpRequestError`

`HttpRequestException.HttpRequestError` is public API and the same in both versions (**Source**). Use it before anything else.

| Value | Seen for | Checked |
| --- | --- | --- |
| `NameResolutionError` | Unknown host. Inner `SocketException` with `HostNotFound` | Ran |
| `ConnectionError` | Refused. Inner `SocketException` with `ConnectionRefused` | Ran |
| `SecureConnectionError` | Every certificate and TLS problem below | Ran |
| `ResponseEnded` | Connection closed before or during the response | Ran |
| `InvalidResponse` | The answer is not HTTP | Ran |
| `HttpProtocolError` | HTTP/2 asked of a server without it | Ran |
| `ProxyTunnelError` | HTTPS through a proxy that refuses. `StatusCode` is 407 | Ran |
| `VersionNegotiationError`, `UserAuthenticationError`, `ExtendedConnectNotSupported`, `ConfigurationLimitExceeded` | Not triggered | Source |

`EnsureSuccessStatusCode()` throws `HttpRequestException` with `HttpRequestError.Unknown` and the `StatusCode` (**Ran**).

## Certificate and TLS texts

All are messages of the inner `AuthenticationException`. The part after the colon has enum names, which are not translated.

| Text contains | Meaning | Checked |
| --- | --- | --- |
| `RemoteCertificateNameMismatch` | Wrong name | Ran |
| `NotTimeValid` | Expired or not valid yet | Ran |
| `UntrustedRoot`, `PartialChain` | Not trusted | Ran for the first |
| "Cannot determine the frame size or a corrupted frame was received." | The port does not speak TLS | Ran |
| "The handshake failed due to an unexpected packet format." | The same | Source |
| "Authentication failed because the remote party sent a TLS alert" | The other side refused, for example without a client certificate | Source |
| "Authentication failed, see inner exception." | No common TLS version, among others | Ran |

## Timeouts

| Case | Exception in the handler | Exception in the app | Checked |
| --- | --- | --- | --- |
| `HttpClient.Timeout` | `TaskCanceledException`, token cancelled | `TaskCanceledException` with `TimeoutException`: "configured HttpClient.Timeout of {0} seconds elapsing" | Ran |
| Cancelled by the app | The same as above | `TaskCanceledException` without `TimeoutException` | Ran |
| `ConnectTimeout` | `TaskCanceledException` with `TimeoutException`: "configured ConnectTimeout". Token **not** cancelled | The same | Ran |

Default values: `HttpClient.Timeout` is 100 seconds. The standard resilience handler allows 10 seconds for each attempt.

## Resilience libraries

Match by full type name, so that no dependency is needed. The scratch app used a stand-in, not Polly itself.

| Type | Rule |
| --- | --- |
| `Polly.Timeout.TimeoutRejectedException` | KOUT.15 |
| `Polly.CircuitBreaker.BrokenCircuitException` and types derived from it | KOUT.16 |
| `Polly.RateLimiting.RateLimiterRejectedException` | KOUT.17 |

## Redirects

| Behaviour | Checked |
| --- | --- |
| `Authorization` is removed on every followed redirect, also to the same host | Ran |
| POST becomes GET after 301 | Ran |
| HTTPS to HTTP is not followed; the 3xx is returned | Source |
| After the maximum number of redirects, the 3xx is returned | Ran |
| .NET 11 also refuses redirects to other schemes | Source |

## Before and after the handlers

These never reach a handler. They are visible only as the exception of the incoming request.

| Case | Exception | Checked |
| --- | --- | --- |
| No absolute address | `InvalidOperationException`: "An invalid request URI was provided." | Ran |
| Same request object sent twice | `InvalidOperationException`: "The request message was already sent." | Ran |
| Body breaks off | `HttpRequestException` with `ResponseEnded` | Ran |
| HTML where JSON was expected | `JsonException` | Ran |

A relative address replaces everything after the last `/` of `BaseAddress`. With `https://x/api` and `orders`, the call goes to `https://x/orders` (**Ran**).

## Source files

At tags `v10.0.0` and `v11.0.0` of [dotnet/runtime](https://github.com/dotnet/runtime/tree/v11.0.0):

- `src/libraries/System.Net.Http/src/System/Net/Http/HttpRequestError.cs`
- `src/libraries/System.Net.Http/src/System/Net/Http/SocketsHttpHandler/RedirectHandler.cs`
- `src/libraries/Microsoft.Extensions.Http/src/DefaultHttpClientFactory.cs`
- `src/libraries/System.Net.Security/src/Resources/Strings.resx`
