# Outgoing calls: rules

`../RULES.md` explains the notation: **C** is confidence (`C` Certain, `L` Likely, `H` Hint), and placeholders carry a masking class.

- `{service:N}` is the client's name. For a client without a name it is the host, which then has class `C`. See "Masking" in `API.md`.
- "Attempt" is one request on the network. "Call" is everything between the app's code and the final result.
- All rules are planned for `2.0`.

## Finding and reaching the service

| ID | Match | C | Why | Fix |
| --- | --- | --- | --- | --- |
| KOUT.1 | `NameResolutionError` with `HostNotFound` or `NoData` | C | The name `{host:C}` does not exist in DNS | Check the spelling and the environment's setting. Inside containers, use the service name, not `localhost` |
| KOUT.2 | `NameResolutionError` with any other socket error | L | The DNS server could not answer for `{host:C}` | Check the network and DNS settings of this machine or container |
| KOUT.3 | `ConnectionError` with `ConnectionRefused`, and the message names the requested address | C | `{address:C}` refused the connection. Nothing is listening there | Start the service, or correct the port. In a container, `localhost` is the container itself |
| KOUT.4 | `ConnectionError` with any other socket error, and the message names the requested address | L | `{address:C}` could not be reached: `{error:N}` | Check firewall, VPN and routing |
| KOUT.5 | `ProxyTunnelError`; or status 407; or `ConnectionError` whose message names another address than the requested one | L | The proxy stopped the call, not `{service:N}` | Check the proxy settings: `HTTPS_PROXY`, `NO_PROXY` or the handler's `Proxy` |

KOUT.5 is Certain for `ProxyTunnelError` and 407. The address must be part of KOUT.3 and KOUT.4: confidence is compared before specificity, so a Certain KOUT.3 would otherwise hide a Likely KOUT.5 and blame the service.

## HTTPS

| ID | Match | C | Why | Fix |
| --- | --- | --- | --- | --- |
| KOUT.6 | `RemoteCertificateNameMismatch` | C | The certificate is not for `{host:C}` | Call the name that is in the certificate, or issue one for this name |
| KOUT.7 | `NotTimeValid`, no name mismatch | C | The certificate of `{host:C}` has expired or is not valid yet | Renew it. If it looks valid, check this machine's clock |
| KOUT.8 | `UntrustedRoot` or `PartialChain`, and neither of the above | C | The certificate of `{host:C}` is not trusted by this machine | Install the issuing authority's certificate. For a local ASP.NET Core service: `dotnet dev-certs https --trust` |
| KOUT.9 | "Cannot determine the frame size" or "unexpected packet format" | L | `{address:C}` does not speak HTTPS on this port | Use `http`, or the service's HTTPS port |
| KOUT.10 | Any other `SecureConnectionError` | L | The secure connection could not be agreed | Check that both sides share a TLS version, and whether a client certificate is required |

**Never suggest turning off certificate checks**, in any text or sample.

KOUT.6 to KOUT.8 match framework text but are Certain, because the exception type, the error code and the enum name together identify one cause.

## Timeouts and cancelled calls

The order of these checks is in `ARCHITECTURE.md`.

| ID | Match | C | Why | Fix |
| --- | --- | --- | --- | --- |
| KOUT.11 | `TimeoutException` that names `ConnectTimeout` | C | No connection within `{time:N}`. The service did not answer at all | Check address and firewall. A longer timeout seldom helps |
| KOUT.12 | Token cancelled, and the time that passed reached the client's `Timeout` | L | `{service:N}` did not finish within the client's timeout of `{time:N}` | Find out why the service is slow. Then set `HttpClient.Timeout` for this client only |
| KOUT.13 | Token cancelled, and the incoming request's caller has gone | H | The caller of this app left, so the call was stopped | Usually nothing |
| KOUT.14 | Token cancelled, and neither a timeout nor a lost caller | H | The app's own code cancelled the call | Look at the `CancellationToken` passed to the call |
| KOUT.15 | `TimeoutRejectedException` | C | A resilience timeout stopped the call after `{time:N}` | Compare the attempt timeout with the service's normal time |

KOUT.12 is Certain when K500.12 finds the `TimeoutException` that names `HttpClient.Timeout`.

## Resilience

| ID | Match | C | Why | Fix |
| --- | --- | --- | --- | --- |
| KOUT.16 | `BrokenCircuitException` | C | The circuit breaker is open, so nothing was sent to `{service:N}` | Look for the earlier failures. They are the real problem |
| KOUT.17 | `RateLimiterRejectedException` | C | This app's own limit for outgoing calls was reached | Raise the limit, or send fewer calls at once |

## Answers that are not valid HTTP

| ID | Match | C | Why | Fix |
| --- | --- | --- | --- | --- |
| KOUT.18 | `ResponseEnded` in a handler | L | `{address:C}` closed the connection without an answer | If the address starts with `http`, the port may need `https`. Otherwise look for a crash or a proxy timeout on the other side |
| KOUT.19 | `InvalidResponse`, `HttpProtocolError` or `VersionNegotiationError` | L | `{address:C}` did not answer with the HTTP version that was asked for | Check the port and the request's `Version` |
| KOUT.20 | `ConfigurationLimitExceeded` | C | The answer is larger than this client allows | Raise `MaxResponseHeadersLength` or `MaxResponseContentBufferSize` |

## Error responses

| ID | Match | C | Why | Fix |
| --- | --- | --- | --- | --- |
| KOUT.21 | 401, and the attempt had no `Authorization` header | L | The call was sent without an `Authorization` header | Add the token in a `DelegatingHandler`. If this service uses another header, check that one |
| KOUT.22 | 401 or 403, `Authorization` was sent, and the final address differs from the first | C | .NET removed the token when it followed a redirect to `{final:C}` | Call the final address directly |
| KOUT.23 | 401, `Authorization` was sent, no redirect | L | `{service:N}` rejected the token`{reason:N}` | Check expiry, audience and environment of the token |
| KOUT.24 | 403, `Authorization` was sent, no redirect | L | `{service:N}` knows the caller, but does not allow this call | Check the scopes or roles of this app's token |
| KOUT.25 | 3xx with a `Location` | H | `{service:N}` redirected, and the redirect was not followed | Call the new address directly |
| KOUT.26 | Status 400 or higher, sent as POST, PUT or PATCH, finished as GET | C | A redirect turned `{method:N}` into GET and dropped the body | Call the final address directly |
| KOUT.27 | 404, and `BaseAddress` has a path that the final address does not start with | L | The path of `BaseAddress` was lost, so the call went to `{path:I}` | End `BaseAddress` with `/`, and do not start the relative address with `/` |
| KOUT.28 | 429, or 503 with `Retry-After` | C | `{service:N}` asked this app to wait`{time:N}` | Respect `Retry-After`, and send fewer calls |
| KOUT.29 | A valid `X-Kaaranam` response header | C | `{service:N}` explains it with `{rules:N}` | Look up that rule, or the other service's log |
| KOUT.30 | 5xx. Fallback | C | `{service:N}` failed. The problem is on its side | Look in its log with this trace ID: `{trace:N}` |

- KOUT.25 is Certain, and not a Hint, when an HTTPS address redirects to HTTP. .NET never follows that.
- `{reason}` in KOUT.23 is only the `error` value of `WWW-Authenticate`, and only if it is one of `invalid_token`, `invalid_request` or `insufficient_scope`. Never show the rest of that header.
- KOUT.29 is always a linked cause. The header comes from outside, so accept only up to five IDs of the form `[A-Z]+[0-9]*\.[0-9]+`, each at most 20 characters.

## Calls that succeed

| ID | Match | C | Why | Fix |
| --- | --- | --- | --- | --- |
| KOUT.35 | Final status below 400, and more than one attempt, of which at least one failed | H | The call to `{service:N}` succeeded only at attempt `{number:N}` | Look at the linked cause of the first failure. It may get worse under load |

Parallel attempts from hedging do not count as failures unless one of them really failed.

## Outside the handlers

These need the exception of the incoming request. They appear through K500.12 only.

| ID | Match | C | Why | Fix |
| --- | --- | --- | --- | --- |
| KOUT.31 | `ResponseEnded`, and the last recorded call returned a response | L | `{service:N}` broke off while sending its answer | Look for a crash or a proxy limit on the other side |
| KOUT.32 | `JsonException`, and the last successful response in this request was not JSON | L | `{service:N}` answered with `{contentType}`, not JSON | Check the address. A login or error page is a common reason |
| KOUT.33 | "An invalid request URI was provided." | C | The call has no full address, because `BaseAddress` is not set | Set `BaseAddress` for this client. Check that the setting exists in this environment |
| KOUT.34 | "The request message was already sent." | C | The same request object was sent twice | Create a new `HttpRequestMessage` for each attempt |
| KOUT.99 | Any other exception in a handler. Fallback | C | The call failed: `{message:X}` | Show the first line of the app's own code |

`{contentType}` in KOUT.32 comes from outside. Treat it like `{sent}` in K415.1: a well-known media type has class `C` and is shown without parameters, anything else has class `I`. Share that list, do not copy it.

KOUT.99 is matched in the outer handler, not through K500.12. KOUT.33 and KOUT.34 are Certain for the same reason as K500.1.

## Rule in the main engine

| ID | Match | C | Why | Fix |
| --- | --- | --- | --- | --- |
| K500.12 | Status 500 or higher, and the request's exception belongs to a recorded call, or matches KOUT.31 to KOUT.34 | C | A call to `{service:N}` failed: `{the KOUT text}` | The fix of that KOUT rule |

- K500.12 takes the confidence of the KOUT rule it names.
- It also covers an app that turns the exception into 502 or 504. K502.1 and K504.1 from version 1.1 then step back: they are for apps without this package, and for calls it cannot see.
- A Hint becomes Likely here, because the failure did reach the caller.
- Add K500.12 to `../RULES.md` in the same change as its code. A test compares that file with the built rules.

## Code samples

Samples follow the limits in `../RULES.md`. Rules that need one: KOUT.12, KOUT.21, KOUT.27, KOUT.33 and KOUT.34.
