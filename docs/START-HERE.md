# Start here with Claude Code

How to work on Kaaranam with Claude Code. `TASKS.md` lists what is done and what comes next, and [README.md](README.md) lists all documents. If you work without it, [CONTRIBUTING](../CONTRIBUTING.md) is enough.

## Before the first session

1. Clone `https://github.com/Acanthus-Dev/Kaaranam`.
2. Install the .NET 11 SDK and the .NET 10 runtime. Tests run on both.
3. Open the repository folder in Claude Code. It reads `CLAUDE.md` automatically.

## Prompt for a task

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
