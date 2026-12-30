# Outgoing calls: architecture

Read `../ARCHITECTURE.md` first. This page has only what is different.

## Flow of one call

1. `HttpClient` builds the final address, adds default headers and starts its timeout.
2. The **outer handler** starts a record: method, address, client name, start time.
3. The app's own handlers run: tokens, retries, circuit breakers.
4. The **inner handler** runs once per attempt. Just before sending, it records the facts of the request. Afterwards it records the status or the exception.
5. The outer handler sees the final result. It returns or rethrows it unchanged.
6. For a failure, the engine chooses one explanation, and the log writer writes it.
7. During an incoming request, the record is also kept with that request's evidence, for K500.12.

## Components

| Component | Responsibility |
| --- | --- |
| `OutgoingHandlerFilter` | An `IHttpMessageHandlerBuilderFilter` that adds both handlers to every factory client |
| Outer handler | One logical call. Decides whether to report |
| Inner handler | One attempt |
| Call record | Facts of the call and its attempts. Thread-safe, because hedging sends attempts in parallel |
| Client registry | Finds the `Timeout` and `BaseAddress` of a client |
| Outgoing engine | Runs the KOUT rules and ranks them |
| Outgoing log writer | Writes the report |
| `OutgoingFailureRule` | K500.12, a rule for the main engine |

## Adding the handlers

- Run the rest of the chain first, then insert the outer handler at the start of `AdditionalHandlers` and add the inner handler at the end.
- Register the filter with `TryAddEnumerable`. It does nothing if the app has no factory client, so it needs no order and no `AddHttpClient()` call.
- The factory's own logging handlers can end up outside or inside ours. That does no harm.
- Override both `SendAsync` and `Send`.
- Handlers are pooled and shared. Keep no state in them.
- The attempts find their call through an `AsyncLocal` set by the outer handler. Set it back afterwards.

**Do not use a `DiagnosticListener`, an `ActivityListener` or a meter.** B4 in `../DECISIONS.md` already rules out listeners. In a test, one subscription made .NET add a `traceparent` header to requests that had none. That breaks OQ1.

## The client registry

A handler cannot see the timeout or base address of its `HttpClient`. Decorate `IHttpClientFactory` with the existing `ServiceDecorator`, and keep a weak reference to the most recent client for each name. Read `Timeout` and `BaseAddress` only when a call has failed, because typed clients set them later in their constructor.

- If the app calls `AddHttpClient` only after `AddKaaranamHttpClient`, the decorator is missing. The startup check then names the two rules that lose detail, KOUT.12 and KOUT.27. All others still work.
- Two clients of the same name can have different settings. Rules that use the registry are therefore Likely.

## When the engine runs

| Moment | Explains |
| --- | --- |
| The outer handler has the final result | Most rules |
| The incoming request has failed with an exception | Problems outside the handlers: broken bodies, wrong content, no address |

Problems of the second kind have no report from the outer handler. The main engine gets them through K500.12.

## Choosing the explanation

1. Take the final exception or response from the outer handler.
2. If it comes from a resilience library, such as an attempt timeout, that rule is the main one. The last attempt's cause is linked.
3. Otherwise run the rules on the last attempt.
4. Rank by confidence, then by specificity, then by the lowest rule number. The fallbacks, KOUT.30 and KOUT.99, run only if nothing else matched. This is the same order as in the main engine.
5. If an earlier attempt failed for another reason, link the first such reason.
6. Report the number of attempts when there was more than one.
7. If the call succeeded, run only KOUT.35, and only when hints are on.

## Link to the app's own response

K500.12 matches when an exception in the incoming request's chain is the same object that a recorded call ended with. Compare by reference, not by type or text.

- It is a main rule with a higher specificity than K500.6 and K500.10.
- It names the client and repeats the KOUT explanation. The code of the other service is not the app's bug, so the fix is that of the KOUT rule.
- `EnsureSuccessStatusCode()` creates a new exception. Match it by `HttpRequestException.StatusCode` and the most recent call with that status. This is Likely.
- Version 1.1 adds K502.1 and K504.2 first. When a recorded call is found, K500.12 replaces them. K502.1 and K504.2 must therefore not match when the evidence has a recorded call for the exception.

## Changes needed in the main package

All are internal. No approved public type changes.

| Change | Why |
| --- | --- |
| Allow internals for `Kaaranam.Http` | Same way as `Kaaranam.JwtBearer` |
| A list of outgoing calls in `RequestEvidence` and `ResponseEvidence` | For K500.12 |
| Make `KaaranamHost.Start()` thread-safe | Today only the startup filter calls it. Hosted services can call other services earlier, and several calls can start it together |
| Add `KOUT` to the reserved IDs, and the new IDs to `PackagedRuleIds` | Otherwise disabling one gives a false warning |
| Move the list of well-known media types out of K415.1 | KOUT.32 needs the same list |
| Split the text layout out of `LogWriter` | Both reports must look the same |

## Traps found by testing

A scratch app on .NET 10 caused these failures on 27 December 2026.

| Trap | Consequence | Required handling |
| --- | --- | --- |
| Inside a handler, `HttpClient.Timeout` and a cancelled call are identical: a cancelled token and the same exception | The two would be confused | See "Timeout or cancelled" below |
| Following a redirect changes the original request: new address, and `Authorization` removed | After the call, it looks as if no token was ever set | Record the facts before sending |
| A POST can become a GET during a redirect | The report would name the wrong method | Record the method before sending |
| Handlers inside the outer one add tokens | The outer handler sees no token | Read the headers in the inner handler |
| A certificate can have several problems at once. A wrong name was reported with an untrusted chain, and an expired one too | The wrong cause is named | Check name, then dates, then trust |
| The body is read after the handlers have finished | A broken body looks like a success | Use the exception of the incoming request |
| When a proxy is down, the message names the proxy's address | The other service is blamed | Compare the address in the message with the requested one |
| Too many redirects give a normal 3xx response, not an exception | The app may treat it as data | KOUT.25 |
| Calling an HTTPS port with `http` ends as "response ended" | It looks like a crash of the other service | KOUT.18 names this possibility |

## Timeout or cancelled

When the token of an attempt is cancelled, use the first match:

1. The final exception has a `TimeoutException` that names `ConnectTimeout`: KOUT.11, Certain.
2. A resilience timeout is the final exception: KOUT.15, Certain.
3. The incoming request's caller has gone (`RequestAborted`): KOUT.13, Hint.
4. The time that passed is at least the client's `Timeout`, less 50 ms: KOUT.12, Likely.
5. Otherwise the app cancelled it: KOUT.14, Hint.

If the exception reaches the incoming request, `HttpClient` has added its own `TimeoutException` by then. K500.12 can therefore say KOUT.12 with Certain.
