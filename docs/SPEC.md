# Specification

## Goal

For any HTTP response an ASP.NET Core app sends, answer one question: **why did I get this?**

An explanation has a rule ID, a confidence level, the cause, the evidence, a fix and, where useful, a code sample.

## Who it is for

Developers building Web APIs and web apps on .NET 10 and .NET 11, in every environment they run.

## In scope for v1.0

| Area | Scope |
| --- | --- |
| App types | Controller Web APIs, Minimal APIs, MVC and Razor Pages |
| Direction | Incoming requests |
| Status codes | Every code is captured. Codes with v1 rules are listed in `RULES.md` |
| CORS | Checked on every request with an `Origin` header, whatever the status |
| Output | Console and logs, response header, response body |
| Environments | All, with every output and masking option set by the developer |
| Extension | Custom rules supplied by the app |

## Out of scope for v1.0

- .NET Framework, and .NET 9 or earlier
- Blazor, SignalR and gRPC. Their requests pass through untouched
- Outgoing `HttpClient` calls. A separate package is planned, see `outgoing/SPEC.md`
- A dashboard or web page
- Sending data to any external service
- Responses created by IIS, nginx or a gateway. The app never sees them
- Native AOT and trimming support

## Functional requirements

| ID | Requirement |
| --- | --- |
| F1 | One call, `builder.Services.AddKaaranam()`, enables everything |
| F2 | Calling it twice has the same effect as calling it once |
| F3 | Each response gets at most one main explanation, plus any linked causes |
| F4 | A response with no matching rule is reported as "No explanation available", with the evidence collected |
| F5 | Successful responses and redirects produce no output unless a CORS rule matches or hints are enabled. From 1.1, also if a redirect rule matches |
| F6 | Every default can be changed in code or in `appsettings.{Environment}.json` |
| F7 | Rules can be disabled by ID; paths and status codes can be ignored |
| F8 | Apps can add their own rules |
| F9 | At startup, one warning lists any collector that could not be attached, with the fix |

## Quality requirements

| ID | Requirement |
| --- | --- |
| Q1 | App behaviour is identical with and without the package, except for the enabled Kaaranam header and body |
| Q2 | A failure inside Kaaranam never reaches the app or the caller |
| Q3 | No secret appears in any output at any masking level |
| Q4 | No evidence is kept after the request ends |
| Q5 | No request body is read or buffered by Kaaranam |
| Q6 | Overhead is measured and published. Target: at most 5 µs and 1.5 KB for a successful request, and at most 15 µs for a failing one |
| Q7 | Safe under concurrent requests and under parallel work inside one request |

## Confidence levels

| Level | Meaning | Wording |
| --- | --- | --- |
| Certain | The framework reported this exact cause | `Why: …` |
| Likely | Evidence fits, but another cause is possible | `Probably: …`, plus what to check |
| Hint | Unusual but may be intentional. Off by default | `Note: …` |
| None | No rule matched | `No explanation available`, plus the evidence |

## Releases

| Version | Content |
| --- | --- |
| 0.1 preview | Engine, collectors, log output, masking; rules for 400, 401, 403, 404 and CORS |
| 1.0 | Remaining v1 rules, header and body output, JWT package, custom rules, rule pages |
| 1.1 | Redirects to sign-in and HTTPS, redirect loops, 408, 412, 416 and 505, and failed calls to other services |
| 1.2 | Hints for 2xx responses |
| 2.0 | New package for outgoing `HttpClient` calls, see `outgoing/SPEC.md`. First as `2.0.0-preview.1` |

The order is 1.0, 1.1, then 2.0. Version 1.2 has no fixed place yet. If it comes after 2.0, its content gets a 2.x number.

The jump to 2.0 is the owner's choice (D19). It breaks nothing in the existing packages, and the changelog should say so.

The published previews already contain everything listed for 1.0. `1.0.0-rc.1` has the same code as `0.1.0-preview.3`; only fixes go in before `1.0.0`. `1.0.0-rc.2` has two: T40 and T41. `1.0.0` adds one, to a text only: T56.
