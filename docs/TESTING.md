# Test plan

All tests run on .NET 10 and .NET 11.

## Two kinds of host

| Host | Use for |
| --- | --- |
| In-memory test server | Most rules |
| Real Kestrel on a free port | K400.9, K413.1, K408.1, K505.1, unhandled exceptions, and anything about what the client receives |

The in-memory server does not raise Kestrel's events and treats unhandled exceptions differently.

## Setups

Run each rule's request in every setup that applies:

| Setup | Environment | Exception handling |
| --- | --- | --- |
| A | Development | Default developer page |
| B | Production | None |
| C | Production | `UseExceptionHandler` with problem details |
| D | Production | An `IExceptionHandler` that handles the error itself |
| E | Development | `UseExceptionHandler` with problem details |

The rule ID must be the same in every setup. Setup E is where .NET 10 turns a binding error into a 500.

## Test groups

### 1. Rules

For each rule in `RULES.md` for the current release:

- One request that triggers it, checking the ID, confidence and wording
- One near-miss request that must not trigger it

### 2. Look-alikes

These pairs give the same status and must get different rules.

| Request 1 | Request 2 | Expected |
| --- | --- | --- |
| No token | Rejected token | K401.1 and K401.11 (K401.3 with the JWT package, if expired) |
| No token | Signed in with the wrong scheme | K401.1 and K401.8 |
| Missing role | Role under another claim name | K403.1 and K403.3 |
| Unknown path | Path that fails a constraint | K404.1 and K404.2 |
| Unknown path | Item not found by the endpoint | K404.1 and K404.3 |
| Validation error | `BadRequest()` in the action | K400.5 and K400.10 |
| Wrong value type | Broken JSON | K400.1 and K400.3 |
| Rate limit | Unhealthy check | K503.1 and K503.2 |
| `DELETE` on a GET route | Preflight without CORS | K405.1 and K405.2 |
| Framework's request timeout | Endpoint returns 504 | K504.1 and KAPP.1 (rc.2) |
| Timeout with the exception handler registered after it | Endpoint returns 499 | K504.1, Likely, and KAPP.1 (rc.2) |

For version 1.1. "Nothing" means no log entry and no header:

| Request 1 | Request 2 | Expected |
| --- | --- | --- |
| Sign-in redirect with `Accept: application/json` | The same with `Accept: text/html` | K302.1 and nothing |
| Sign-in redirect with a token | Sign-in redirect without any of the signs | K302.1 with K401.2 linked, and nothing |
| `fetch` with `Sec-Fetch-Dest: empty` | The same as a prefetch | K302.1 and nothing |
| Missing role, JSON requested | Missing role, page requested | K302.2 with K403.1 linked, and nothing |
| Redirect to a sign-in page | The sign-in page redirects to itself, page requested | K302.1 or nothing, and K300.3 |
| HTTPS redirect with a token | HTTPS redirect without token and body | K307.1 and nothing |
| HTTPS redirect of a preflight | HTTPS redirect of a POST with a body | K307.2 and K307.1 |
| HTTPS redirect with a token | The same with `X-Forwarded-Proto: https` | K307.1 and K300.2 |
| `X-Forwarded-Proto: https`, not handled | The same with `UseForwardedHeaders()` from a trusted proxy | K300.2, and no redirect |
| `/a` redirects to `/a` | `/a` redirects to `/b` | K300.1 and nothing |
| `/a` redirects to `/a` | The same, and sets a cookie | K300.1 and nothing |
| `/A` redirects to `/a` | `/a` redirects to `/a?page=2` | Nothing for both |
| Body sent too slowly | Endpoint returns 408 | K408.1 and KAPP.1 |
| Range past the end of a file | Endpoint returns 416 | K416.1 and KAPP.1 |
| `If-Match` with an old `ETag` | Endpoint returns 412 without a condition | K412.1 and KAPP.1 |
| `HttpClient` cannot connect | Database cannot connect | K502.1 and K500.6 |
| `HttpClient` timeout | Framework's request timeout during a call | K504.2 and K504.1 |
| Failed call escapes | Endpoint catches it and returns 502 | K502.1 and KAPP.1 |

### 3. Linked causes

- 401 with an `Origin` header and no CORS evaluation: main K401.1, linked KCORS.3
- Binding error in setup E on .NET 10: main K400.1, linked K500.11
- 200 with a blocked origin: main KCORS.1

### 4. No interference

Run the test app with and without Kaaranam, with header and body off. Compare status, headers and body for every endpoint. They must be identical, including:

- 1,000 successful requests in a row, with no Kaaranam output
- Streaming, file and WebSocket responses
- Responses changed by `UseStatusCodePages`
- An app with no authentication, no authorization and no CORS

Also check that the app's own console output does not change at its usual log levels.

### 5. Secrets

Send known marker values as a token, cookie, password field, connection string and private key. Cause as many different errors as possible at each masking level. Search every log line, header and body for the markers. Any match fails the build.

Include an exception whose message contains a full JWT.

From 1.1, also put markers into the return address and the `state` value of a sign-in redirect.

### 6. Robustness

- A rule, a collector and an output that throw: the response is unchanged and one warning is logged
- 200 parallel requests with different failures: no evidence is mixed between requests
- An endpoint that runs parallel work and logs from each branch
- A client that disconnects halfway
- `AddKaaranam()` called twice, and called before `AddAuthentication()`

### 7. Performance

Measure requests per second and allocated bytes, with and without the package, for a successful request, a 404 and a 401. Publish the result in `BENCHMARKS.md`, and compare it with the target there.

## Current state of evidence

All groups above are automated and run on .NET 10 and .NET 11. The performance results are in `BENCHMARKS.md`.

| Covered with the real thing | Covered in another way |
| --- | --- |
| Kestrel for rejected requests, unhandled exceptions and the comparison with and without the package | WebSockets on the in-memory server; the refused origin (K403.6) on Kestrel |
| Signed tokens and `AddJwtBearer` | Identity provider that cannot be reached: an address without a server |
| PostgreSQL for K500.4 and a refused connection for K500.6 | K500.5 and other K500.6 cases on SQLite |

The PostgreSQL tests need the environment variable `KAARANAM_TEST_POSTGRES` with a connection string. Without it they are skipped. CI sets it on Linux only.
