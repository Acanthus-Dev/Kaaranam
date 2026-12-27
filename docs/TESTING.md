# Test plan

All tests run on .NET 10 and .NET 11.

## Two kinds of host

| Host | Use for |
| --- | --- |
| In-memory test server | Most rules |
| Real Kestrel on a free port | K400.9, K413.1, unhandled exceptions, and anything about what the client receives |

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

### 6. Robustness

- A rule, a collector and an output that throw: the response is unchanged and one warning is logged
- 200 parallel requests with different failures: no evidence is mixed between requests
- An endpoint that runs parallel work and logs from each branch
- A client that disconnects halfway
- `AddKaaranam()` called twice, and called before `AddAuthentication()`

### 7. Performance

Measure requests per second and allocated bytes, with and without the package, for a successful request, a 404 and a 401. Publish the result. The owner then sets the target.

## Current state of evidence

A prototype checked these on .NET 10 only. It is not part of this repository.

| Confirmed by running | Not yet run |
| --- | --- |
| Capture for 401, 403, 404, 405, 406, 415, 400 binding, 503 rate limit, 500 and CORS | Anything on .NET 11 |
| Header on error responses | Real JWT failures |
| Body added to empty error responses | Extra field in existing problem details |
| Kestrel bad-request event | K500.4, K500.5 and K500.6 against real databases |
| .NET 10 binding error becoming 500 in setup E | Minimal API validation, antiforgery and host filtering |
