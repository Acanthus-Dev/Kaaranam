# Decisions

## Made by the owner

| ID | Decision | Date |
| --- | --- | --- |
| D1 | The name is Kaaranam | 27 Dec 2026 |
| D2 | Support .NET 10 and .NET 11 | 27 Dec 2026 |
| D3 | Support controller APIs, Minimal APIs, MVC and Razor Pages first | 27 Dec 2026 |
| D4 | Incoming requests first; outgoing calls later | 27 Dec 2026 |
| D5 | Output goes to console and logs, and to the response header or body | 27 Dec 2026 |
| D6 | The package runs in all environments, and developers control the options and masking in each | 27 Dec 2026 |
| D7 | Explanations give the cause, the fix and a code sample | 27 Dec 2026 |
| D8 | Tokens and passwords stay hidden even when masking is off | 27 Dec 2026 |
| D9 | Header and body are off by default outside Development | 27 Dec 2026 |
| D10 | Free and open source, in `Acanthus-Dev/Kaaranam` | 27 Dec 2026 |
| D11 | The public types in `API.md` are approved for 1.0 | 27 Dec 2026 |
| D12 | Performance target: see `SPEC.md`, Q6 | 27 Dec 2026 |
| D13 | Publishing waits for the owner's go, for every version | 27 Dec 2026 |
| D14 | The NuGet IDs start with `Acanthus.`. The repository, projects, assemblies and namespaces stay `Kaaranam` | 27 Dec 2026 |
| D15 | The first published version is `0.1.0-preview.1`. A release starts from a version tag, such as `v0.1.0-preview.1` | 27 Dec 2026 |
| D16 | K415.1 shows well-known media types at every masking level except Strict. All other values of that header stay class `I` | 29 Dec 2026 |
| D17 | `1.0.0-rc.1` follows `0.1.0-preview.3` with the same code. Only fixes go in before `1.0.0` | 29 Dec 2026 |
| D18 | Outgoing calls get their own package, planned in `outgoing/` | 27 Dec 2026 |
| D19 | It is first published as `2.0.0-preview.1`. All packages always share one version | 30 Dec 2026 |
| D20 | Order after 1.0: first the rules of 1.1, then the package for outgoing calls | 30 Dec 2026 |
| D21 | Work on 1.1 and 2.0 can start now, on separate branches. `main` takes only fixes until `1.0.0` is out | 30 Dec 2026 |
| D22 | A call that succeeded after retries is reported only when hints are on | 30 Dec 2026 |
| D23 | The two problems found in `1.0.0-rc.1` are fixed before `1.0.0`: the wrong explanation of a request timeout, and unexplained errors that hide each other in production. They are released as `1.0.0-rc.2` | 30 Dec 2026 |
| D24 | Kaaranam stays silent when the caller has left, as in B7. The planned rule K499.1 is dropped | 30 Dec 2026 |
| D25 | A redirect to a sign-in page is explained only if the request looks like an API call | 30 Dec 2026 |
| D26 | A redirect to HTTPS is explained only if a token or a body was sent | 30 Dec 2026 |
| D27 | Only an address that redirects to itself is reported as a loop. Nothing is kept between requests | 30 Dec 2026 |
| D28 | Version 1.1 already gives a short explanation when a failed call to another service ends the request | 30 Dec 2026 |
| D29 | The wording fix of K400.1 (T56) goes straight into `1.0.0`, without a `1.0.0-rc.3` | 30 Dec 2026 |
| D30 | The pages for users live in this repository, and the site copies them from the latest release tag. They are written before `1.0.0` (T57) | 30 Dec 2026 |
| D31 | Only the newest version gets fixes. Each .NET version is supported as long as Microsoft supports it. Semantic versioning from `1.0.0` on | 30 Dec 2026 |
| D32 | The documents say openly that Kaaranam cannot recognise every secret, and that the app's owner is responsible for the logs. A recognisable secret in the output stays a bug | 31 Dec 2026 |

## Version 1.1, approved by the owner

Proposed while planning and approved on 30 December 2026. They go a little further than D23 to D28.

| ID | Decision | Reason |
| --- | --- | --- |
| V1 | T41 also separates different statuses and exception types of the same rule | D23 was about unexplained errors. The same mistake hides explained ones too |
| V2 | K302.2: API call sent to the "access denied" page | The same problem as D25, for a caller who is signed in |
| V3 | K307.2: CORS check redirected to HTTPS, although it has no token or body | Browsers always block the call, and their message does not name the reason |
| V4 | K300.2 and K300.3: two more loops that one request can prove | HTTPS behind a proxy, and a sign-in page that requires signing in |
| V5 | `Location` is never shown | It can contain return addresses and sign-in values |
| V6 | 1.1 is first published as `1.1.0-preview.1` | Redirects get output for the first time, so try it before it becomes a promise |

## Outgoing calls, approved by the owner

Proposed while planning and approved on 30 December 2026.

| ID | Decision | Reason |
| --- | --- | --- |
| R1 | Package `Acanthus.Kaaranam.HttpClient`, namespace `Kaaranam.Http` | The ID says what it is for. The namespace must not hide the class `HttpClient` |
| R2 | Replaced by D19 | The first plan was `0.2.0-preview.1`, which is lower than `1.0.0-rc.1` |
| R3 | Only clients from `IHttpClientFactory` | Reaching the others needs a listener. That added a tracing header to calls in a test, and B4 already rules listeners out |
| R4 | An error status is reported only if a rule matches | Apps often expect a 404 or 409 |
| R5 | Hide the host in Strict, and show the client name | Host names are configuration, which Strict hides everywhere else |
| R6 | Cancelled calls are Hints, so they are off by default | Most are intentional |
| R7 | Never suggest turning off certificate checks | It hides the problem and removes the protection |
| R8 | No custom rules for outgoing calls in the first version | Less public API to promise |

## Defaults approved by the owner

Proposed while planning and approved on 27 December 2026.

| ID | Decision | Reason |
| --- | --- | --- |
| P1 | MIT licence | Simple, and common for .NET packages |
| P2 | Do not register a missing framework service; warn at startup instead | Registering one could change an app that does not use it |
| P3 | JWT rules in a separate package | The main package stays free of extra dependencies |
| P4 | Outside Development, log the same rule and route once per 60 seconds | Scanners would otherwise fill production logs |
| P5 | Skip the added body when the caller accepts `text/html` | Browsers should keep the app's normal pages |
| P6 | The header has rule IDs only | Headers are often logged by proxies and other tools |
| P7 | No AOT or trimming support in v1.0 | MVC does not support it, and it would limit the design |

## Made while building, approved by the owner

The documents left these open or disagreed. Approved on 27 December 2026.

| ID | Decision | Reason |
| --- | --- | --- |
| B1 | Code samples use placeholders such as `<role>` | `OUTPUT-AND-MASKING.md` showed the app's own names, `RULES.md` forbids them |
| B2 | Claim types in K403.3 have class `C` | `RULES.md` said `N`, the class table in `OUTPUT-AND-MASKING.md` says `C` |
| B3 | Seven "nothing else matched" rules are fallbacks, whatever their confidence | Otherwise a Certain K500.99 would always hide a Likely K500.6 |
| B4 | No `DiagnosticListener` | Listening adds a line to the app's own log. Kestrel's log event gives the same facts |
| B5 | Specificity and masking classes are not public | A custom rule wins at equal confidence, and its text is scrubbed. Both can be added later without a breaking change |
| B6 | `Microsoft.Bcl.Cryptography` is pinned to 10.0.16 | The version that `JwtBearer` brings has a known high-severity vulnerability. This makes it a visible dependency of `Kaaranam.JwtBearer` |
| B7 | No output when the caller has disconnected | Nobody received the response |
| B8 | Accept one more framework line in stack traces on the developer page | It comes from listening to `ExecutingEndpoint`, which shows whether an endpoint ran. Without it, more explanations would blame the wrong code |

## Rejected

| Option | Reason |
| --- | --- |
| Development only | The owner wants every environment |
| Setting `JwtBearerEvents` for the app | It could overwrite the app's own events. Wrapping the authentication service works for every scheme |
| Parsing formatted log text | Structured values are safer, and formatted text may contain secrets |
| Explaining only 4xx codes | Rate limits, CORS and exceptions need other codes |
| `DiagnosticListener` for exceptions and Kestrel | See B4 |
| A dashboard | Others already offer one. A clear console message is the point of this package |
