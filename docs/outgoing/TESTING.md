# Outgoing calls: test plan

All tests run on .NET 10 and .NET 11, on Linux and Windows.

## Test servers

No test uses the internet.

| Server | For |
| --- | --- |
| A raw TCP listener | Closed connections, invalid answers, a server that never answers, redirects, exact headers seen |
| The same with TLS and certificates made in the test | KOUT.6 to KOUT.10 |
| Kestrel | Normal responses, HTTP/2, `X-Kaaranam` |
| A port that was opened and closed again | KOUT.3 |
| The name `no-such-host.invalid` | KOUT.1. This ending is reserved and never exists |

Remove proxy variables from the test process, except in the proxy tests.

## 1. Rules

One matching and one near-miss call for each rule, as in `../TESTING.md`.

## 2. Look-alikes

| Call 1 | Call 2 | Expected |
| --- | --- | --- |
| `HttpClient.Timeout` | Cancelled by the app | KOUT.12 and KOUT.14 |
| Cancelled by the app | Caller of the app has gone | KOUT.14 and KOUT.13 |
| `ConnectTimeout` | `HttpClient.Timeout` while connecting | KOUT.11 and KOUT.12 |
| Service refused | Proxy refused | KOUT.3 and KOUT.5 |
| 503 with `Retry-After` | 503 without | KOUT.28 and KOUT.30 |
| Expired, untrusted certificate | Valid, untrusted certificate | KOUT.7 and KOUT.8 |
| Wrong name, untrusted certificate | Untrusted certificate | KOUT.6 and KOUT.8 |
| 401 without a token | 401 with a token | KOUT.21 and KOUT.23 |
| 401 with a token | The same after a redirect | KOUT.23 and KOUT.22 |
| 404 with a lost base path | 404 for a missing item | KOUT.27 and no report |
| Closed before the answer | Closed during the body | KOUT.18 and KOUT.31 |

## 3. Retries

- Three failed attempts: one report, "Attempts: 3"
- Refused, then timeout: main KOUT.12 or KOUT.15, linked KOUT.3
- Failed, then successful: no report by default, and KOUT.35 with the first cause linked when hints are on
- Parallel attempts: no mixed facts
- Real Polly through `AddStandardResilienceHandler`: attempt timeout, total timeout and open circuit

## 4. Link to the app's response

Run in setups A to E of `../TESTING.md`:

- An endpoint lets the exception escape: K500.12 names the KOUT rule
- `EnsureSuccessStatusCode()` on a 401
- An exception handler turns the exception into 502 and 504: K500.12, not K502.1 or K504.2. Without this package: K502.1 and K504.2
- The endpoint catches the exception and returns 502 itself: the outgoing report, and KAPP.1 for the response
- The endpoint catches the exception and returns 200: only the outgoing report
- Two parallel calls, one fails: K500.12 names the right one

## 5. No interference

Compare with and without the package:

- Request headers as the server received them, byte for byte, with and without a current `Activity`
- The same response object, and the same exception object with the same type and message
- Synchronous `Send`
- Streaming with `ResponseHeadersRead`, large uploads and downloads
- A test that replaces the primary handler, as many apps do
- The factory's own log lines

## 6. Secrets

Put marker values in the `Content-Type`, `WWW-Authenticate` and `X-Kaaranam` headers of the answer, and in the token, an API key header, a cookie, the query string, the user information of the address and the proxy address. Search all output at every masking level. Any match fails the build.

## 7. Robustness

- A rule or log writer that throws: the call is unaffected
- A call from a hosted service before the server has started
- 200 parallel calls through one client
- A call that outlives the incoming request
- `AddKaaranamHttpClient()` called twice, before `AddHttpClient()`, and without `AddKaaranam()`

## 8. Performance

A successful call to an in-memory handler, with and without the package. Report time and bytes to the owner.
