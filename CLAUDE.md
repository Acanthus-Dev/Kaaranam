# Kaaranam

Kaaranam (காரணம், "reason" in Tamil) is a NuGet package for ASP.NET Core. It explains why the app sent an HTTP response: the cause, the evidence and the fix.

## Read before coding

| When | Read |
| --- | --- |
| Always, first | `docs/SPEC.md`, then the current task in `docs/TASKS.md` |
| Touching collectors, the engine or DI | `docs/ARCHITECTURE.md` and `docs/FRAMEWORK-CONTRACTS.md` |
| Writing or changing a rule | `docs/RULES.md` |
| Writing any output | `docs/OUTPUT-AND-MASKING.md`, and "Rules for outputs" in `docs/ARCHITECTURE.md` |
| Changing a public type | `docs/API.md` |
| Writing for users | `docs/README.md` lists the pages. The site publishes them, so keep internal notes out |
| Writing tests | `docs/TESTING.md` |
| Working on outgoing `HttpClient` calls | `docs/outgoing/SPEC.md` first, then the page there for the kind of work. Tasks are in `docs/outgoing/TASKS.md` |
| Wondering why something is the way it is | `docs/DECISIONS.md` |

If two documents disagree, stop and ask. Do not pick one silently.

## Rules that must never be broken

1. **Never change the app's behaviour.** No status code, decision, redirect or existing body may change. Exceptions are rethrown unchanged.
2. **Never break a request.** An error inside Kaaranam is caught, reported once, and the request continues.
3. **Never output a secret.** Tokens, cookies, passwords and connection strings stay hidden at every masking level, including `Off`. Exception messages can contain whole tokens, so scrub them too.
4. **Never guess with confidence.** A rule that relies on message text is `Likely` at most, unless `docs/RULES.md` says otherwise.
5. **Rule IDs are permanent.** Never renumber or reuse one.

## Technical ground rules

- Target `net10.0` and `net11.0`. Build with the current .NET 11 SDK.
- C# with nullable enabled and warnings as errors.
- `Kaaranam.AspNetCore` depends only on the ASP.NET Core shared framework. JWT types belong in `Kaaranam.JwtBearer`, and outgoing calls in `Kaaranam.Http`.
- Public types need XML documentation. Everything else is `internal`.
- Use framework event names, categories and message texts exactly as listed in `docs/FRAMEWORK-CONTRACTS.md`. Keep them in one constants file.

## How to work

- Do one task from `docs/TASKS.md` at a time, in order. Each has its own acceptance checks.
- Until `1.0.0` is released, `main` takes only fixes. New work goes on the branches listed under "Later" in `docs/TASKS.md`.
- Write the failing-request test before the rule.
- Run all tests on both target frameworks before calling a task done.
- When a task is done, tick it in `docs/TASKS.md` in the same change.
- If the framework behaves differently from the documents, trust the observed behaviour, record it in `docs/FRAMEWORK-CONTRACTS.md`, and mention it in your summary.

## Ask the owner first

- Adding any dependency
- Changing a public API, a default or a rule's meaning
- Publishing to NuGet, creating a release or changing the licence
