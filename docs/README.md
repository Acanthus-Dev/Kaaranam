# Documents

## For users

| Page | What it answers |
| --- | --- |
| [README](../README.md) | What Kaaranam is, how to set it up, and examples |
| [How it works](guide/how-it-works.md) | How to read an explanation, 401 or 403, and CORS |
| [Production](guide/production.md) | Log levels, structured values, Serilog and Application Insights |
| [Troubleshooting](guide/troubleshooting.md) | Nothing appears, or a warning at startup |
| [Versions and upgrades](guide/versions.md) | Which .NET versions, and how to update |
| [Rules](rules/README.md) | One page for each rule |
| [API](API.md) | Every option, and custom rules |
| [Output and masking](OUTPUT-AND-MASKING.md) | The exact formats, and what is hidden |
| [Benchmarks](BENCHMARKS.md) | What Kaaranam costs per request |
| [Changelog](../CHANGELOG.md) | What changed in each version |
| [Security policy](../SECURITY.md) | How to report a security problem |

The same pages are on [acanthuslabs.org/kaaranam](https://acanthuslabs.org/kaaranam/), for the latest release.

## For contributors

Start with [CONTRIBUTING](../CONTRIBUTING.md).

| Document | What is in it |
| --- | --- |
| [SPEC](SPEC.md) | What the package must do, and what it must not |
| [ARCHITECTURE](ARCHITECTURE.md) | Components, request flow, timing and rules for outputs |
| [FRAMEWORK-CONTRACTS](FRAMEWORK-CONTRACTS.md) | The exact events, types and messages of ASP.NET Core that Kaaranam uses |
| [RULES](RULES.md) | Every rule: match, confidence, wording and fix. The source of truth for rules |
| [TESTING](TESTING.md) | The test plan and the look-alike cases |
| [DECISIONS](DECISIONS.md) | What was decided, and why |
| [TASKS](TASKS.md) | What is done and what comes next |
| [PUBLISHING](PUBLISHING.md) | How a version gets to NuGet |
| [outgoing/](outgoing/SPEC.md) | The plan for outgoing `HttpClient` calls |
| [START-HERE](START-HERE.md) | How to work on this repository with Claude Code |
