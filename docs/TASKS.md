# Tasks

Work in order. A task is done when its checks pass on .NET 10 and .NET 11.

## M0. Repository

- [ ] **T01. Solution skeleton.** Create the projects listed in `ARCHITECTURE.md`, shared build settings, central package versions, `.editorconfig` and `.gitignore`.
  - Done when an empty solution builds and one placeholder test passes on both frameworks.
- [ ] **T02. Continuous integration.** Build and test on Linux and Windows for every pull request.
  - Done when a failing test blocks the pull request. No publishing step.
- [ ] **T03. Test app and test host.** Add the setups A to E from `TESTING.md` as reusable fixtures.
  - Done when one simple endpoint can be called in all five setups, in memory and on real Kestrel.

## M1. Engine

- [ ] **T04. Core types.** Evidence, explanation, confidence, rule interface and options from `API.md`.
  - Done when option precedence and environment defaults are covered by unit tests.
- [ ] **T05. Engine.** Producer order, ranking, linked causes and the "None" result.
  - Done when unit tests with invented evidence cover ordering, ties, throwing rules and disabled rules.
- [ ] **T06. Masker and scrubber.**
  - Done when every class is tested at every level, and the secret cases in `TESTING.md` group 5 pass as unit tests.

## M2. Collectors

- [ ] **T07. Startup filter and outer middleware.** Includes exception catch and rethrow, and the ignored paths.
  - Done when an escaping exception reaches the server unchanged and evidence is cleared after each request.
- [ ] **T08. Log listener.**
  - Done when the binding events are captured with the app's log level at Warning, and the app's console is unchanged.
- [ ] **T09. Exception collector.** Three sources, as described in the trap table.
  - Done when the original exception and endpoint are found in setups A to E.
- [ ] **T10. Authentication and authorization collectors.**
  - Done when no-result, failed and succeeded are told apart, and failed requirements are recorded for a 403.
- [ ] **T11. CORS and routing collectors.**
  - Done when allowed, blocked and preflight requests are recorded, and 405 and 415 endpoints are recognised.
- [ ] **T12. MVC result collector.**
  - Done when model errors are captured for `[ApiController]`, plain MVC and Razor Pages.
- [ ] **T13. Startup check.**
  - Done when calling `AddKaaranam()` too early gives one clear warning, and an app without authentication gives none.

## M3. Rules for 0.1

Write the look-alike tests for each group first.

- [ ] **T14. 400 rules:** K400.1 to K400.6 and K400.10
- [ ] **T15. 401 rules:** K401.1, K401.2 and K401.8 to K401.11
- [ ] **T16. 403 rules:** K403.1 to K403.4 and K403.7
- [ ] **T17. 404 rules:** K404.1 to K404.4
- [ ] **T18. CORS rules:** KCORS.1 to KCORS.4
- [ ] **T19. Shared rules:** K500.11, K500.99 and KAPP.1

## M4. Log output and 0.1 preview

- [ ] **T20. Log writer.** Both formats, structured values, levels and repeat suppression.
  - Done when 1,000 identical 404s in Production give one line and a skipped count.
- [ ] **T21. No-interference, secret and robustness tests.** `TESTING.md` groups 4, 5 and 6.
- [ ] **T22. Sample app and README check.** Every command and snippet in `README.md` works as written.
- [ ] **T23. Package metadata.** IDs, description, tags, icon, licence, README and source link.
  - Done when the package installs into a new app from a local folder. **Stop here and ask the owner before publishing.**

## M5. Response output

- [ ] **T24. Prove the problem details field.** Build the smallest version of both routes in `OUTPUT-AND-MASKING.md` and report what works before continuing.
- [ ] **T25. Header writer.**
- [ ] **T26. Body writer.** Every row of the situation table in `OUTPUT-AND-MASKING.md` has a test.
- [ ] **T27. Visibility warning** when header or body is on outside Development.

## M6. Remaining v1.0 rules

- [ ] **T28. K400.7, K400.8 and K400.9**
- [ ] **T29. K403.5 and K403.6**
- [ ] **T30. K405.1, K405.2, K406.1, K413.1 and K415.1**
- [ ] **T31. K503.1 and K503.2**
- [ ] **T32. K500.1, K500.2, K500.3 and K500.7 to K500.10**
- [ ] **T33. K500.4, K500.5 and K500.6.** Use a real PostgreSQL in a container for K500.4.
- [ ] **T34. JWT package:** K401.3 to K401.7, tested with real signed tokens and `AddJwtBearer`.
  - Done when each rule replaces K401.11, and no token appears in any output.

## M7. Release 1.0

- [ ] **T35. Custom rules.** `AddKaaranamRule`, reserved IDs and failure handling.
- [ ] **T36. Rule pages.** One short page per rule in `docs/rules/`: cause, evidence, fix and example.
- [ ] **T37. Benchmarks.** Publish the results and ask the owner for a target.
- [ ] **T38. API review.** List every public type for the owner to approve.
- [ ] **T39. Release candidate.** Full test plan, changelog and version 1.0.0-rc.1. **Stop and ask the owner before publishing.**

## Later

Versions 1.1, 1.2 and 2.0 are described in `SPEC.md`. Plan their tasks when 1.0 is out.
