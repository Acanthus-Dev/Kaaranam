# Outgoing calls: public API

A proposal. The owner approves it before the first release (H16).

## Registration

```csharp
builder.Services.AddHttpClient("catalog", c => c.BaseAddress = new Uri("https://catalog.example/api/"));

builder.Services.AddKaaranam();
builder.Services.AddKaaranamHttpClient();   // best after AddHttpClient
```

Without `AddKaaranam()`, a startup warning says so and calls run normally.

## Options

| Option | Type | Default |
| --- | --- | --- |
| `Enabled` | bool | `true` |
| `IgnoredClients` | list of client names | Empty |
| `IgnoredHosts` | list of host names | Empty |
| `IgnoredStatusCodes` | list of codes | Empty |

```csharp
builder.Services.AddKaaranamHttpClient(options => options.IgnoredHosts.Add("telemetry.example"));
```

The configuration section is `Kaaranam:HttpClient`. Everything else comes from the main options: `Output.Log`, `Output.CodeSamples`, `Output.Hints`, `Output.RepeatWindow`, `Masking` and `DisabledRules`.

## Public types

| Type | Members |
| --- | --- |
| `KaaranamHttpClientExtensions` | `AddKaaranamHttpClient(Action<KaaranamHttpClientOptions>? configure = null)` |
| `KaaranamHttpClientOptions` | `Enabled`, `IgnoredClients`, `IgnoredHosts`, `IgnoredStatusCodes` |

Custom rules for outgoing calls are not part of the first version. Adding them later breaks nothing.

## Output

Category `Kaaranam`, event name `OutgoingExplanation`. The report goes to the log only. The response header and body change only through K500.12.

Development:

```
GET https://catalog.example/api/prices   catalog   KOUT.12   Likely
Probably:  catalog did not finish within the client's timeout of 5 s
Fix:       Find out why the service is slow. Then set HttpClient.Timeout for this client only
Attempts:  3, in 5.0 s
Also:      KOUT.3  the first attempt was refused
```

Everywhere else, one line:

```
Outgoing GET catalog KOUT.12 Likely. Why: … Fix: … TraceId: …
```

| Case | Level |
| --- | --- |
| Exception, or status 500 and higher | Warning |
| Other statuses | Information |
| Hints | Debug |

Structured values: `RuleId`, `Confidence`, `Direction` (`Outgoing`), `Client`, `Method`, `Host`, `StatusCode`, `Attempts`, `DurationMs`, `Why`, `Fix`, `LinkedRules`, `TraceId`.

Repeat suppression uses the rule and the client name, or the host for a client without a name.

## Masking

| Value | Class | In Strict |
| --- | --- | --- |
| Client name, method, status, durations | `N` | Shown |
| Host and port | `C` | Hidden. "Another service" is used if the client has no name |
| Path | `I` | Hidden |
| Query string, user information, header values | Not recorded | Never shown |

- Put the result before the name in any list of facts, such as `Refused (catalog)`. The secret scrubber hides the word after names such as `Bearer ` or `ApiKey: `. This was issue #8.
- Header values from the other service are not trusted. Show only values from a fixed list.

A client name that contains `://` or `@` is treated as an address, class `C`.
