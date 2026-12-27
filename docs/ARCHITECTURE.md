# Architecture

## Request flow

1. An `IStartupFilter` adds the outer middleware before everything else in the app.
2. The outer middleware creates the evidence for this request. It stores it in `HttpContext.Features` and in an `AsyncLocal`, so the log listener can find it.
3. The app runs normally. Collectors add evidence as the framework reports it.
4. The engine turns the status code and evidence into an explanation.
5. Masking is applied. Outputs write the result.
6. The `AsyncLocal` is cleared.

## Components

| Component | Responsibility |
| --- | --- |
| `KaaranamStartupFilter` | Places the outer middleware first and runs the startup check |
| Outer middleware | Owns the request's evidence, catches and rethrows exceptions, triggers output |
| Evidence | Thread-safe record of facts. Created only when the first fact arrives |
| Collectors | Turn framework signals into evidence |
| Engine | Finds the producer, matches rules, ranks them, links causes |
| Rules | Small classes, one per rule ID, with no I/O |
| Masker | Applies the masking level and always removes secrets |
| Outputs | Log, header and body writers |

## Collectors

| Collector | How it attaches | Evidence |
| --- | --- | --- |
| Authentication | Decorates `IAuthenticationService` | Scheme, succeeded, no result, failure exception; challenge and forbid calls |
| Authorization | Decorates `IAuthorizationMiddlewareResultHandler` | Policy requirements, failed requirements, failure reasons, challenged or forbidden |
| CORS | Decorates `ICorsService` | Policy, result, preflight or not |
| Routing | Reads `GetEndpoint()` and the registered `EndpointDataSource` | Endpoint, route pattern, built-in 405 and 415 endpoints |
| Framework logs | Private `ILoggerProvider` | Selected events only, listed in `FRAMEWORK-CONTRACTS.md` |
| MVC result | Global `IAlwaysRunResultFilter`, running first | Result type and model state errors |
| Exceptions | Outer catch, `IExceptionHandlerFeature`, diagnostic event | Original exception and endpoint |
| Server | `DiagnosticListener` | Kestrel bad requests that never reach the app |

## Attaching the decorators

- Decorate only a service that is already registered. Keep its original lifetime and implementation, including internal framework types.
- **Do not register a missing service.** That could change an app that does not use authentication or CORS, or lose framework metrics.
- `AddKaaranam()` therefore belongs after the app's own `AddAuthentication`, `AddAuthorization` and `AddCors` calls.
- The startup check resolves each service and compares it with what was attached. If something was registered later, log one warning: name the inactive collector and tell the developer to move `AddKaaranam()` below that call.

## The log listener

- Binding failures are logged at `Debug`, which apps normally hide. Add provider-specific filter rules so only Kaaranam's provider receives those categories at `Debug`.
- Do not change the app's own log levels or providers. Its console must not become noisier.
- Accept only the listed category and event name pairs. Ignore everything else without formatting it.
- Never capture the `Kaaranam` category, to avoid loops.
- Read structured values from the log state by name. Do not parse the formatted text.

## Finding the producer

Check in this order and stop at the first match:

1. Server rejection
2. Exception, including `BadHttpRequestException`
3. Rate limiter, host filter or other limit
4. Routing: no endpoint, or a built-in 405 or 415 endpoint
5. Authentication or authorization
6. Binding or validation
7. The app's own code

CORS is evaluated separately on every request with an `Origin` header. Its result is linked to the main explanation, or becomes the main one if the response is otherwise successful.

## Choosing one explanation

1. Run the enabled rules for that producer and status code.
2. Order by confidence: Certain, Likely, Hint.
3. Within one level, the more specific rule wins. Each rule declares a specificity number.
4. An app's custom rule wins a tie against a built-in rule.
5. If nothing matches, use the "None" result.

## Timing

The engine can run up to three times for one request, because outputs are written at different moments.

| Moment | Used for | Note |
| --- | --- | --- |
| Problem details being created | Extra body field | The response status may not be set yet; use `ProblemDetails.Status` |
| `Response.OnStarting` | Header | Register it first, so that it runs last |
| After the app finishes | Log, and the body of an empty error response | Final result |

Cache the result and recompute only when new evidence has arrived. If the final result differs from the header already sent, log the final one.

## Traps found by testing

| Trap | Consequence | Required handling |
| --- | --- | --- |
| `UseExceptionHandler` clears the endpoint | A 500 looks like "no route matched" | Take the endpoint from `IExceptionHandlerFeature` |
| An app's `IExceptionHandler` that handles the error suppresses the diagnostic event | The exception seems to be missing | Read `IExceptionHandlerFeature` |
| With the developer exception page, the prototype's outer middleware did not see that feature | The exception seems to be missing | Read the `UnhandledException` diagnostic event |
| With no handler, the exception escapes and the server resets the response | Header and body are lost | Log only |
| On .NET 10, `UseExceptionHandler` turns `BadHttpRequestException` into 500. .NET 11 keeps its status | The same bad request gives 500 or 400 | Read `BadHttpRequestException.StatusCode` before looking at the response status |
| In Development, Minimal API binding failures throw instead of only logging | Different evidence for the same mistake | Rules accept both forms |
| A blocked CORS call is often 200 on the server | It looks successful | Evaluate CORS on every request with an `Origin` |

## Projects

| Project | Content |
| --- | --- |
| `src/Kaaranam.AspNetCore` | Engine, collectors, outputs and rules without extra dependencies |
| `src/Kaaranam.JwtBearer` | Rules K401.3 to K401.7 |
| `tests/Kaaranam.Tests` | Unit and end-to-end tests |
| `tests/Kaaranam.TestApp` | App with one failing endpoint per rule |
| `samples/Kaaranam.Sample` | Small app for trying the package |
| `benchmarks/Kaaranam.Benchmarks` | Overhead measurement |
