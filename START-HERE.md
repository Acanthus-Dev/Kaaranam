# Start here

These documents contain everything Claude Code needs to work on Kaaranam. All tasks for 1.0 are built, and the first published version is `0.1.0-preview.1`. `docs/TASKS.md` lists what still needs the owner.

## Before the first session

1. Clone `https://github.com/Acanthus-Dev/Kaaranam`.
2. Install the .NET 11 SDK and the .NET 10 runtime. Tests run on both.
3. Open the repository folder in Claude Code. It reads `CLAUDE.md` automatically.

## First prompt

```
Read CLAUDE.md, docs/SPEC.md, docs/ARCHITECTURE.md and docs/TASKS.md.
Tell me in a few lines what you will build in milestone M0, and list anything
in the documents that is unclear or contradictory. Then do task T01 only.
```

## Prompt for each later task

```
Do the next unticked task in docs/TASKS.md. Read the documents CLAUDE.md
lists for that kind of work first. Write the tests first, run them on
.NET 10 and .NET 11, tick the task, and summarise what changed and anything
that differed from the documents.
```

## Prompt at the end of each milestone

```
Review milestone M<number> against docs/SPEC.md and the rules in CLAUDE.md.
Look for: changed app behaviour, leaked secrets, wrong confidence levels,
and missing tests. Report the problems before fixing them.
```

## Document map

| File | Purpose |
| --- | --- |
| `CLAUDE.md` | Standing instructions for Claude Code |
| `README.md` | Public README for GitHub and NuGet |
| `docs/SPEC.md` | What the package must do, and what it must not |
| `docs/ARCHITECTURE.md` | Components, request flow and timing |
| `docs/FRAMEWORK-CONTRACTS.md` | Exact ASP.NET Core events, types and messages to use |
| `docs/RULES.md` | Every rule: match, confidence, wording and fix. Also the rules planned for 1.1 |
| `docs/OUTPUT-AND-MASKING.md` | Log, header and body formats, and masking |
| `docs/API.md` | Public API and configuration |
| `docs/TESTING.md` | Test plan and look-alike cases |
| `docs/TASKS.md` | Ordered tasks with acceptance checks |
| `docs/outgoing/` | Plan for the next package, which explains failed `HttpClient` calls. It comes after version 1.1. Its tasks are H01 to H17 |
| `docs/DECISIONS.md` | Decisions made and why |
| `docs/rules/` | One page per rule, for users of the package |
| `docs/BENCHMARKS.md` | What the package costs per request |
| `docs/PUBLISHING.md` | How to publish a version to NuGet |
| `CHANGELOG.md` | What changed in each version |
| `SECURITY.md` | How to report a security problem privately |
| `LICENSE` | MIT licence |
