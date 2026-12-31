# Changelog

## 1.0.0 (31 December 2026)

First stable version. Compared with `1.0.0-rc.2`, one text changed and the documents grew.

- K400.1 names the type of an optional or array parameter: `int` for `int? count`, and `int[]` for `int[] ids`. Before, it said `Nullable<…>` and `int<…>`.
- New pages: how it works, production, troubleshooting, and versions and upgrades. Every rule page shows the real output.
- `Acanthus.Kaaranam.JwtBearer` has its own README.
- The security policy says what Kaaranam cannot recognise, and what to check before you use it with real data.
- The packages link to the documents at https://acanthuslabs.org/kaaranam/.

## 1.0.0-rc.2 (30 December 2026)

Second release candidate for version 1.0, with two fixes.

- New rule K504.1: when the app's own request timeout ends a request, Kaaranam says so. Before, it said with full certainty that the endpoint had returned the status itself.
- In production, a different problem on the same route is no longer hidden as a repeat. An entry is now skipped only if the rule, route, status, type of exception and linked rules are all the same. Before, a 422 after a 409 from the same endpoint was not logged.

## 1.0.0-rc.1 (30 December 2026)

First release candidate for version 1.0. The code is the same as in `0.1.0-preview.3`. If no serious problem is found, it becomes `1.0.0`.

From `1.0.0` on, the public API, the options and the rule IDs follow semantic versioning: a breaking change needs a new major version.

## 0.1.0-preview.3 (29 December 2026)

- K404.1 suggests routes for the request's HTTP method first, and says so if no close route accepts it. Before, the right route could be missing from the list (#7).
- When no rule matches, the evidence shows the sign-in result of every scheme, such as `NoResult (Bearer)`. Before, it was hidden for `Bearer` and `Basic` (#8).
- K415.1 shows a well-known `Content-Type`, such as `text/plain`, at the masking level Standard, and no longer shows its parameters. Other values stay hidden (#9).
- The README explains when `AddProblemDetails()` is needed (#6).

## 0.1.0-preview.2 (27 December 2026)

The code is the same as in `0.1.0-preview.1`.

- The README, which is also the page on nuget.org, now explains the problem and has examples, defaults, safety and limits.

## 0.1.0-preview.1 (27 December 2026)

First preview, for .NET 10 and .NET 11.

- `Acanthus.Kaaranam.AspNetCore`: explains 400, 401, 403, 404, 405, 406, 413, 415, 500 and 503 responses, CORS problems and host filtering.
- `Acanthus.Kaaranam.JwtBearer`: explains expired tokens, wrong audience, wrong issuer, wrong signature and identity provider settings that could not be loaded.
- Output to the log, the `X-Kaaranam` header and a `kaaranam` field in problem details. Header and body are on in Development only.
- Three masking levels. Tokens, cookies, passwords, private keys and connection string secrets are hidden at every level.
- Custom rules with `AddKaaranamRule`.
