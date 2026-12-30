# Outgoing calls: tasks

The first task starts when version 1.1 is built (D20). Work on the branch `next/2.0`, see "Later" in `../TASKS.md`. Work in order. A task is done when its checks pass on .NET 10 and .NET 11.

## Part 1. Foundation

- [ ] **H01. Confirm the contracts.** Turn every row of `CONTRACTS.md` into a contract test, on Linux and Windows, .NET 10 and .NET 11.
  - Done when each row is marked **Tested**, and every difference is written down. Report differences that affect a rule before continuing.
- [ ] **H02. Prepare the main package.** The changes listed in `ARCHITECTURE.md`.
  - Done when all existing tests pass and the public API is unchanged.
- [ ] **H03. New project.** `src/Kaaranam.Http`, solution, package settings and exact version reference, as in `Kaaranam.JwtBearer`.
  - Done when an empty package builds. No publishing.
- [ ] **H04. Handlers and call record.**
  - Done when group 5 of `TESTING.md` passes, before any rule exists.
- [ ] **H05. Client registry and startup check.**
  - Done when `Timeout` and `BaseAddress` are found for basic, named and typed clients.

## Part 2. Rules

Write the look-alike tests of each group first.

- [ ] **H06. Engine and log writer.** Ranking, attempts, linked causes, levels and repeat suppression, with KOUT.35 and KOUT.99
- [ ] **H07. Reaching the service:** KOUT.1 to KOUT.5
- [ ] **H08. HTTPS:** KOUT.6 to KOUT.10
- [ ] **H09. Timeouts and resilience:** KOUT.11 to KOUT.17, also with real Polly in the test project only
- [ ] **H10. Invalid answers:** KOUT.18 to KOUT.20
- [ ] **H11. Error responses:** KOUT.21 to KOUT.30

## Part 3. Link and release

- [ ] **H12. Link to the app's response:** K500.12 and KOUT.31 to KOUT.34
  - Done when group 4 passes in all five setups.
- [ ] **H13. Secrets, robustness and options.** Groups 6 and 7 of `TESTING.md`.
- [ ] **H14. Benchmark.** Give the owner the numbers and ask for a target.
- [ ] **H15. Documents.** A page for every KOUT rule and K500.12, a README section, sample endpoints, and the documentation tests extended to this folder.
- [ ] **H16. API review.** Ask the owner to approve the public types in `API.md`.
- [ ] **H17. Release preparation.** Add the package to `release.yml`, `PUBLISHING.md` and the changelog, as `2.0.0-preview.1`. Update the README, which says that outgoing calls are not covered, and check the rivals again. The release needs a tag on `main`, so `1.0.0` and `1.1.0` must be out first. The new package ID may need its own step in the nuget.org trusted publishing policy; check this first. **Stop and ask the owner before publishing.**
