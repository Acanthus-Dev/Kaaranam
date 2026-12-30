# Architecture

## Request flow

1. An `IStartupFilter` adds the outer middleware before everything else in the app.
2. The outer middleware creates a small state holder for this request. The evidence in it is created only when the first fact arrives. The holder is stored in `HttpContext.Features` and in an `AsyncLocal`, so the log listener can find it.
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
| Exceptions | Outer catch, `IExceptionHandlerFeature`, problem details context, developer page log event | Original exception and endpoint |
| Server | Framework logs: Kestrel `ConnectionBadRequest` | Kestrel bad requests that never reach the app |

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
- **Do not subscribe to the `DiagnosticListener`.** As soon as anything listens, MVC takes another path and writes an extra `ActionMethodExecuted` line to the app's own log.
- Read structured values from the log state by name. Do not parse the formatted text.

## Finding the producer

Check in this order and stop at the first match:

1. Server rejection
2. Exception, including `BadHttpRequestException`
3. The app's own request timeout
4. Rate limiter, host filter or other limit
5. Routing: no endpoint, or a built-in 405 or 415 endpoint
6. Authentication or authorization
7. Binding or validation
8. The app's own code

CORS is evaluated separately on every request with an `Origin` header. Its result is linked to the main explanation, or becomes the main one if the response is otherwise successful.

## Choosing one explanation

1. Run the enabled rules for that producer and status code.
2. Order by confidence: Certain, Likely, Hint.
3. Within one level, the more specific rule wins. Each rule declares a specificity number.
4. An app's custom rule wins against a built-in rule of the same confidence, whatever the specificity.
5. **Fallback rules** run only if nothing else matched. They are K400.10, K401.10, K401.11, K403.7, K404.1, K500.99 and KAPP.1. Without this step, "Certain before Likely" would let K500.99 hide K500.6.
6. If nothing matches, use the "None" result. Its rule ID in the log is `KNONE`.

"Endpoint ran" is read from the `ExecutingEndpoint` log event. Without it, a middleware that stops the request after routing would be blamed on the endpoint.

## Rules for outputs

`OUTPUT-AND-MASKING.md` describes the result, for users. These rules are for whoever changes it.

- Use the route pattern, not the raw path, whenever an endpoint is known.
- Limit the number of tracked repeats, so that memory cannot grow without bound.
- Never put a cause or a value in the header.
- Never call `AddProblemDetails()` for the app: that would change its own responses.
- When a value is hidden, the sentence must still make sense.
- In Strict, do not suggest close routes in the response body. Logs may include them.
- The scrubber runs on every value of every class, at every level, as the last step before output.
- Collectors must not store raw credentials in evidence at all. Record only facts such as "Authorization header present: yes".
- Regular expressions run with a short timeout. If one times out, hide the whole value.
- **The `Location` header is never shown**, at any level and in any output. It can contain return addresses and the `state` value of a sign-in.

There are two routes to existing problem details, both tested on .NET 10 and .NET 11. MVC results are changed in the result filter. The field is removed from the object again after writing, because an app may reuse it. All others use `ProblemDetailsOptions.CustomizeProblemDetails`, after calling the app's own callback. `Results.Problem()` without `AddProblemDetails()` is written by the framework without any service that can be extended.

## Redirects (version 1.1)

Today a status below 400 leaves the engine at once. From 1.1:

1. Status 301, 302, 303, 307 and 308 reach the engine. All others below 400, also 304, keep the fast path.
2. For these statuses, only the rules of the producer "Redirect" and the CORS rules run. Custom rules do not run, as for successful responses.
3. If no redirect rule matches, there is no result: never `KNONE`, and never a fallback.
4. For K302.1 and K302.2, the best K401 or K403 rule is linked, including the fallback K401.11.

New facts are internal: whether the request looks like an API call, whether it has a body, whether a proxy reported HTTPS, how `Location` relates to the request's own address, and whether the response sets a cookie. Store these answers, not the header values.

Read `Location` as late as possible, because later middleware may change it.

A redirect that a rule matches is logged at Information and gets the header, but no body. Add this row to the table of situations in `OUTPUT-AND-MASKING.md`, and "redirects" to its table of log levels.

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
| With the developer exception page, the prototype's outer middleware did not see that feature | The exception seems to be missing | Read the `UnhandledException` log event, which comes before the page is written |
| With no handler, the exception escapes and the server resets the response | Header and body are lost | Log only |
| On .NET 10, `UseExceptionHandler` turns `BadHttpRequestException` into 500. .NET 11 keeps its status | The same bad request gives 500 or 400 | Read `BadHttpRequestException.StatusCode` before looking at the response status |
| In Development, Minimal API binding failures throw instead of only logging | Different evidence for the same mistake | Rules accept both forms |
| An empty response starts after the outer middleware has ended | The evidence is gone when `OnStarting` runs | Write the header at the end of the middleware when the response has not started |
| Error pages run the pipeline a second time | The endpoint is that of the error page | Keep the first endpoint, or read it from the exception or re-execute feature |
| Browsers send `Origin` on same-origin `POST` requests | A CORS rule would match without a CORS problem | Ignore requests whose origin has the same host |
| Kestrel reports a bad request also for requests that reached the app, and while it reads an unused body | The same problem is reported twice | Skip exceptions that passed the outer middleware or came from Kestrel's body drain |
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
