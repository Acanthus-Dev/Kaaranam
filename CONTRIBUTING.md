# Contributing to Kaaranam

Thank you for helping. A report of a wrong explanation is as welcome as code.

## Before you start

- **A wrong or missing explanation:** [open an issue](https://github.com/Acanthus-Dev/Kaaranam/issues) with the rule ID and the status code. Remove private data first.
- **A secret in the output:** do not open an issue. The [security policy](SECURITY.md) says how to report it privately.
- **Anything larger than a small fix:** open an issue first, so that we can agree on the approach.

## What cannot change

- **The app's behaviour.** Kaaranam never changes a status code, a decision, a redirect or an existing body. Exceptions are rethrown unchanged.
- **Requests keep working.** An error inside Kaaranam is caught, reported once, and the request continues.
- **Secrets stay hidden**, at every masking level.
- **No confident guesses.** A rule that relies on the text of a message is `Likely` at most.
- **Rule IDs.** Never renumber one or use it again.
- **Dependencies.** `Acanthus.Kaaranam.AspNetCore` uses only the ASP.NET Core shared framework. Ask before you add a dependency to any package.

[DECISIONS](docs/DECISIONS.md) lists what is already settled.

## Build and test

You need the .NET 11 SDK and the .NET 10 runtime. Tests run on both.

```
dotnet build
dotnet test
```

One group of tests needs PostgreSQL and is skipped without it. To run it, set `KAARANAM_TEST_POSTGRES` to a connection string. CI always runs it on Linux.

To try a change by hand, run the sample:

```
dotnet run --project samples/Kaaranam.Sample --framework net10.0
```

## Add or change a rule

1. Read [RULES](docs/RULES.md) and describe the rule there.
2. Write the failing-request test first, and a test for a look-alike: a similar request with another cause.
3. Use the framework's names exactly as they are in [FRAMEWORK-CONTRACTS](docs/FRAMEWORK-CONTRACTS.md).
4. Add or update its page in `docs/rules/`. Copy the output from a real run in Development and in Production. A test checks the shape of the page.

## Pull requests

- One topic for each pull request.
- A fix comes with a test that failed before.
- Warnings are errors, and public types need XML documentation.
- Update the documents and the [changelog](CHANGELOG.md) if the behaviour changes.
- Never publish an estimated number. Figures come from a run that others can repeat.
- Tests must pass on Linux and Windows.

Until `1.0.0` is released, `main` takes only fixes.

## Licence

Contributions are accepted under the [MIT licence](LICENSE).
