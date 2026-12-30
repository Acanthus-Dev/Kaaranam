# Tasks

Work in order. A task is done when its checks pass on .NET 10 and .NET 11.

## Open for the owner

Everything up to T39 is built and tested. Next are two fixes for `1.0.0` (T40 to T42), then version 1.1 (T43 to T54).

Published: `0.1.0-preview.1` on 27 December 2026 (T23 and T39). The steps for the next version are in `PUBLISHING.md`.

Settled on 27 December 2026: the protection of `main` (T02), the performance target (T37), the public types (T38) and the decisions B1 to B8.

## M0. Repository

- [x] **T01. Solution skeleton.** Create the projects listed in `ARCHITECTURE.md`, shared build settings, central package versions, `.editorconfig` and `.gitignore`.
  - Done when an empty solution builds and one placeholder test passes on both frameworks.
- [x] **T02. Continuous integration.** Build and test on Linux and Windows for every pull request.
  - Done when a failing test blocks the pull request. No publishing step.
- [x] **T03. Test app and test host.** Add the setups A to E from `TESTING.md` as reusable fixtures.
  - Done when one simple endpoint can be called in all five setups, in memory and on real Kestrel.

## M1. Engine

- [x] **T04. Core types.** Evidence, explanation, confidence, rule interface and options from `API.md`.
  - Done when option precedence and environment defaults are covered by unit tests.
- [x] **T05. Engine.** Producer order, ranking, linked causes and the "None" result.
  - Done when unit tests with invented evidence cover ordering, ties, throwing rules and disabled rules.
- [x] **T06. Masker and scrubber.**
  - Done when every class is tested at every level, and the secret cases in `TESTING.md` group 5 pass as unit tests.

## M2. Collectors

- [x] **T07. Startup filter and outer middleware.** Includes exception catch and rethrow, and the ignored paths.
  - Done when an escaping exception reaches the server unchanged and evidence is cleared after each request.
- [x] **T08. Log listener.**
  - Done when the binding events are captured with the app's log level at Warning, and the app's console is unchanged.
- [x] **T09. Exception collector.** Three sources, as described in the trap table.
  - Done when the original exception and endpoint are found in setups A to E.
- [x] **T10. Authentication and authorization collectors.**
  - Done when no-result, failed and succeeded are told apart, and failed requirements are recorded for a 403.
- [x] **T11. CORS and routing collectors.**
  - Done when allowed, blocked and preflight requests are recorded, and 405 and 415 endpoints are recognised.
- [x] **T12. MVC result collector.**
  - Done when model errors are captured for `[ApiController]`, plain MVC and Razor Pages.
- [x] **T13. Startup check.**
  - Done when calling `AddKaaranam()` too early gives one clear warning, and an app without authentication gives none.

## M3. Rules for 0.1

Write the look-alike tests for each group first.

- [x] **T14. 400 rules:** K400.1 to K400.6 and K400.10
- [x] **T15. 401 rules:** K401.1, K401.2 and K401.8 to K401.11
- [x] **T16. 403 rules:** K403.1 to K403.4 and K403.7
- [x] **T17. 404 rules:** K404.1 to K404.4
- [x] **T18. CORS rules:** KCORS.1 to KCORS.4
- [x] **T19. Shared rules:** K500.11, K500.99 and KAPP.1

## M4. Log output and 0.1 preview

- [x] **T20. Log writer.** Both formats, structured values, levels and repeat suppression.
  - Done when 1,000 identical 404s in Production give one line and a skipped count.
- [x] **T21. No-interference, secret and robustness tests.** `TESTING.md` groups 4, 5 and 6.
- [x] **T22. Sample app and README check.** Every command and snippet in `README.md` works as written.
- [x] **T23. Package metadata.** IDs, description, tags, icon, licence, README and source link.
  - Done when the package installs into a new app from a local folder. **Stop here and ask the owner before publishing.**

## M5. Response output

- [x] **T24. Prove the problem details field.** Build the smallest version of both routes in `OUTPUT-AND-MASKING.md` and report what works before continuing.
- [x] **T25. Header writer.**
- [x] **T26. Body writer.** Every row of the situation table in `OUTPUT-AND-MASKING.md` has a test.
- [x] **T27. Visibility warning** when header or body is on outside Development.

## M6. Remaining v1.0 rules

- [x] **T28. K400.7, K400.8 and K400.9**
- [x] **T29. K403.5 and K403.6**
- [x] **T30. K405.1, K405.2, K406.1, K413.1 and K415.1**
- [x] **T31. K503.1 and K503.2**
- [x] **T32. K500.1, K500.2, K500.3 and K500.7 to K500.10**
- [x] **T33. K500.4, K500.5 and K500.6.** Use a real PostgreSQL in a container for K500.4.
- [x] **T34. JWT package:** K401.3 to K401.7, tested with real signed tokens and `AddJwtBearer`.
  - Done when each rule replaces K401.11, and no token appears in any output.

## M7. Release 1.0

- [x] **T35. Custom rules.** `AddKaaranamRule`, reserved IDs and failure handling.
- [x] **T36. Rule pages.** One short page per rule in `docs/rules/`: cause, evidence, fix and example.
- [x] **T37. Benchmarks.** Publish the results and ask the owner for a target.
- [x] **T38. API review.** List every public type for the owner to approve.
- [x] **T39. Release candidate.** Full test plan, changelog and version. The owner chose `0.1.0-preview.1` (D15). **Stop and ask the owner before publishing.**

## M8. Fixes for 1.0.0

Work on `main`, by pull request. Both problems are in `1.0.0-rc.1`.

- [x] **T40. A request timeout is blamed on the endpoint.** When ASP.NET Core's own request timeout ends a request, Kaaranam says "Certain: the endpoint returned 504 itself". Add K504.1 as described in `RULES.md`, "Version 1.0.0-rc.2", with its rule page.
  - Listen to the two events in `FRAMEWORK-CONTRACTS.md` that are marked rc.2. Add a producer "Timeout" after "Exception".
  - In the same change, set the label of K504.1 from `rc.2` to `1.0`. A test compares the rows marked `0.1` and `1.0` with the built rules, so an earlier change would fail.
  - Done when the framework's timeout gives K504.1 in all five setups, with a changed `TimeoutStatusCode`, and with `UseExceptionHandler()` after `UseRequestTimeouts()`; and an endpoint that returns 504 or 499 itself still gives KAPP.1.
- [x] **T41. Repeat suppression hides different problems.** The key is only rule and route. In Production, this hides a 422 after a 409 from the same endpoint (both KAPP.1), a second type of exception after the first (both K500.99), and a 416 after a 412 without a route (both `KNONE`).
  - New key: rule, route, status, type name of the root exception, and IDs of the linked rules. Keep the limit of 1,000 entries.
  - Update "Repeat suppression" in `OUTPUT-AND-MASKING.md` in the same change.
  - Done when each of these pairs gives two entries, and 1,000 identical 404s still give one line and a skipped count.
- [x] **T42. Second release candidate.** Changelog and version `1.0.0-rc.2`. Add `1.0.0-rc.1` to the table in `PUBLISHING.md`, where it is missing. **Stop and ask the owner before publishing.**
- [x] **T56. K400.1 names optional and array types badly.** For `int? count` it says "expects `Nullable<…>`", and for `int[] ids` "expects `int<…>`". Found while checking the owner's test of `1.0.0-rc.2`.
  - Done when they read `int` and `int[]` in all five setups, and other generic types keep their form.
- [x] **T57. Pages for users.** The guide in `docs/guide/`, `docs/README.md`, `CONTRIBUTING.md`, a README for the JwtBearer package, and the real output on every rule page. `API.md` and `OUTPUT-AND-MASKING.md` are for users now. Their internal notes are in `ARCHITECTURE.md`.
  - Done when tests check the shape of every rule page, and every code sample on the new pages compiles.
- [ ] **T55. Version 1.0.0.** After the owner has tested `1.0.0-rc.2` in a real app: the same code plus T56 if nothing serious was found, otherwise `1.0.0-rc.3` first. Changelog with the date in place of "Unreleased", version, README status, and no `--prerelease` in both READMEs. The GitHub release is not a pre-release. **Stop and ask the owner before publishing.**

## M9. Version 1.1

Work on `next/1.1`, in order. It can start now, but merge T40 and T41 into it before T43.

- [ ] **T43. Contracts.** Turn every row marked 1.1 in `FRAMEWORK-CONTRACTS.md` into a contract test on both frameworks.
  - Done when each row is marked **Tested**. Report differences that affect a rule before continuing.
- [ ] **T44. Redirects in the engine.** Let the five redirect statuses reach the engine, with a producer "Redirect", and add the new facts to the evidence. See "Redirects" in `ARCHITECTURE.md`. No rule yet.
  - Done when an unmatched redirect gives no output, a 304 still takes the fast path, and the public API is unchanged.
- [ ] **T45. Look-alike tests.** Write the 1.1 pairs of `TESTING.md` group 2 first.
- [ ] **T46. Sign-in redirects:** K302.1 and K302.2, with the linked reason
- [ ] **T47. HTTPS redirects:** K307.1 and K307.2
- [ ] **T48. Loops:** K300.1 to K300.3
- [ ] **T49. Server and conditions:** K408.1, K412.1, K416.1 and K505.1
- [ ] **T50. Calls to other services:** K502.1 and K504.2
- [ ] **T51. Secrets, no interference and robustness.** `TESTING.md` groups 4, 5 and 6 for the new rules, with markers in `Location`, in the query and in the exception of a failed call.
- [ ] **T52. Documents.** A page for each new rule, the README, and sample endpoints. Extend the pattern in `DocumentationTests` to `1.1`.
  - Done when that test compares all rules marked `0.1`, `1.0` and `1.1`.
- [ ] **T53. Benchmark.** Add an ordinary redirect, and compare with the target in `SPEC.md`, Q6.
- [ ] **T54. Preview.** After `1.0.0` is published: merge to `main`, changelog and version `1.1.0-preview.1`. **Stop and ask the owner before publishing.**

## Later

| Order | Work | Tasks | Branch |
| --- | --- | --- | --- |
| 1 | Version 1.1: redirects, timeouts, 502 and 504 | T43 to T54 | `next/1.1`, from `main` |
| 2 | Version 2.0: outgoing calls | H01 to H17 in `outgoing/TASKS.md` | `next/2.0`, from `next/1.1` when 1.1 is built |

Until `1.0.0` is out, `main` takes only fixes. Merge every fix into the branches too. After that, `next/1.1` and later `next/2.0` go to `main` by pull request. A release is possible only from `main`.

Version 1.2 is described in `SPEC.md`.
