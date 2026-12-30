# Troubleshooting

## Nothing appears

| What you see | Likely cause | What to do |
| --- | --- | --- |
| No explanations at all | The log level hides them. Those for 4xx have the level `Information` | Set `Logging:LogLevel:Kaaranam` to `Information` |
| 500s are explained, 401s and 404s are not | The same | The same |
| Nothing, even with the right level | `Enabled` or `Output.Log` is `false`, perhaps in an environment variable, or the path or status is in an ignore list | Look for `Kaaranam` in all your settings |
| One line, then nothing for the same request | Outside Development, the same problem is logged once in 60 seconds | Wait, or set `Output.RepeatWindow` to zero |
| The caller sees an error, but the app logs nothing | A proxy or gateway answered, or the caller left before the answer | Look at the proxy's log |
| Header or body is missing on a server | They are on only in Development | [Turn them on](https://github.com/Acanthus-Dev/Kaaranam/blob/main/docs/API.md#options), if only people you trust can call the app |

## The header is there, but not the body

| Situation | Why |
| --- | --- |
| The response already has a body | Kaaranam never changes an existing body, except to add a field to problem details |
| The caller accepts `text/html`, as a browser does | JSON would be shown in place of a page |
| `Results.Problem()` in a Minimal API | It needs `builder.Services.AddProblemDetails()` |
| A `HEAD` request | It never has a body |

If an exception leaves the app and nothing handles it, there is neither a header nor a body. The server drops everything written so far and sends an empty 500. The log has the explanation.

## The explanation is less exact than expected

| What you see | Likely cause | What to do |
| --- | --- | --- |
| `K400.10` for a validation error in a Minimal API | `AddProblemDetails()` is missing | Add `builder.Services.AddProblemDetails()` |
| `K400.10` for a wrong parameter | The log listener is not active, often because of Serilog | See [Serilog](https://github.com/Acanthus-Dev/Kaaranam/blob/main/docs/guide/production.md#serilog) |
| `K401.11` for a JWT | The second package is missing | Install `Acanthus.Kaaranam.JwtBearer` and call `AddKaaranamJwtBearer()` |
| Role names are missing, or values are `***` | Masking | Set `Masking.Level` to `Standard`. Secrets stay hidden at every level |
| `KNONE` | No rule fits | See [When no rule matches](https://github.com/Acanthus-Dev/Kaaranam/blob/main/docs/guide/how-it-works.md#when-no-rule-matches) |

## Warnings at startup

**"These Kaaranam collectors are not active, so some responses cannot be explained: …"**

Something was registered after `AddKaaranam()`, and replaced what Kaaranam had attached. The warning names it. Move `AddKaaranam()` below that call. If it names "framework logs", look for `ClearProviders()` or Serilog.

**"Kaaranam explanations are visible to callers in the response header and body, outside Development."**

You turned on the header or the body, or both. If that is what you want, ignore the warning.

**"Masking.Patterns contains an invalid regular expression. It is ignored."**

Correct the pattern. Until then, it hides nothing.

**A warning about a rule ID or another setting**

A rule in `DisabledRules` does not exist, a custom rule uses a reserved ID, or a setting has a value that does not fit. The app starts anyway, without that setting.

**"Kaaranam failed in … The response is not affected. This is reported once."**

This is a bug in Kaaranam or in one of your own rules. Your app is not affected. If it is not your rule, please [open an issue](https://github.com/Acanthus-Dev/Kaaranam/issues) with the text of the warning.

## Installing

| What you see | Likely cause | What to do |
| --- | --- | --- |
| `NU1605` (package downgrade) or `NU1608` (outside of dependency constraint) | The two packages have different versions | Give both the same version |
| `NU1202` (not compatible) | The project targets .NET 9 or older | Kaaranam needs .NET 10 or .NET 11 |

## Still stuck

[Open an issue](https://github.com/Acanthus-Dev/Kaaranam/issues) with the rule ID, the status code, the .NET version and the order of the calls in your `Program.cs`. Remove private data first.
