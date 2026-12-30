# Outgoing calls: specification

Status: planned and approved. No code exists yet. Version 1.1 is built first (D20).

## Goal

For a failed `HttpClient` call, answer one question: **why did my call to another service fail?**

The main package explains the responses an app sends. This package explains the calls an app makes. Both use the same engine ideas, wording, masking and log.

```
GET https://localhost:7001/prices   catalog   KOUT.8   Certain
Why:  The certificate of localhost:7001 is not trusted by this machine
Fix:  For a local ASP.NET Core service, run: dotnet dev-certs https --trust
```

## Package

| Item | Value |
| --- | --- |
| NuGet ID | `Acanthus.Kaaranam.HttpClient` |
| Project | `src/Kaaranam.Http` |
| Namespace | `Kaaranam.Http` |
| Depends on | `Acanthus.Kaaranam.AspNetCore`, exactly the same version |
| Other dependencies | None. `Microsoft.Extensions.Http` is part of the ASP.NET Core shared framework |
| First version | `2.0.0-preview.1`. The other two packages are published with the same version |

Do not use the namespace `Kaaranam.HttpClient`. Code in the `Kaaranam` namespaces would then read `HttpClient` as a namespace, not as the class.

## In scope

| Area | Scope |
| --- | --- |
| Clients | Every client from `IHttpClientFactory`: basic, named, typed and keyed, and libraries built on it, such as Refit |
| Apps | ASP.NET Core apps on .NET 10 and .NET 11, including their background services |
| Failures | Exceptions, timeouts, and responses that a rule can explain |
| Retries | Each attempt is recorded. The report is written once, for the whole call |
| Link | When a failed call makes the app fail, the app's own explanation names the call |

## Out of scope

- `new HttpClient()`. No handler can be added to it without changing the app's code
- Clients that build their own pipeline, such as the Azure SDK
- gRPC calls. They pass through untouched
- Worker services and console apps without ASP.NET Core
- Changing, retrying or repairing a call
- Reading request or response bodies
- A list of successful or slow calls. Other tools do this well

## Requirements

| ID | Requirement |
| --- | --- |
| O1 | One call, `AddKaaranamHttpClient()`, covers every client from the factory |
| O2 | It works in any order relative to `AddHttpClient` |
| O3 | Each logical call gives at most one report, however many attempts it had |
| O4 | A call that ends well gives no report. If it needed retries, there is a Hint, which is off by default |
| O5 | A failure with an exception always gives a report, unless the reason is a Hint |
| O6 | An error status gives a report only if a rule matches. Apps often expect a 404 or 409 |
| O7 | A timeout and a cancelled call are told apart, or the text says that both are possible |
| O8 | Rules, clients, hosts and status codes can be switched off |

## Quality requirements

These come on top of Q1 to Q7 in `../SPEC.md`.

| ID | Requirement |
| --- | --- |
| OQ1 | No header is added to, removed from or changed in any request. This includes tracing headers |
| OQ2 | The app receives the same response object or the same exception object as without the package |
| OQ3 | Query strings and user information in addresses are never recorded |
| OQ4 | Synchronous `Send` works as well as `SendAsync` |
| OQ5 | A failure inside this package never fails a call |
| OQ6 | Overhead is measured for a successful call. The owner sets the target after the first measurement |

## Rivals on NuGet, checked on 27 December 2026

Check again before the first release.

| Package | What it does | Difference |
| --- | --- | --- |
| `LogsNet.HttpClient` | Logs outgoing timeouts, network errors and error statuses | Its page says timeouts and cancelled calls look the same, and it gives no causes or fixes |
| `HttpLens` | Shows traffic and groups retries in a dashboard | Its page does not mention causes |
| `HttpClient.Resilience.Analyzers` | Finds risky `HttpClient` and Polly code while building | Never sees a real failure |
| `Microsoft.Extensions.Http.Diagnostics` | Logging, redaction and latency | Its page does not mention causes |

14 searches found no package that explains the cause of a failed call and how to fix it. Unusual wording could still hide one, and only the first of four result pages was read for `HttpRequestException`.
