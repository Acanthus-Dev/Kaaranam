# Production

The defaults are made for production: one log line for each problem, private values hidden, and nothing visible to your callers. You do not have to change anything to run Kaaranam there. This page is about using those lines well.

**Before you use it with real data,** read [what to check](https://github.com/Acanthus-Dev/Kaaranam/blob/main/SECURITY.md#your-part). Kaaranam hides the secrets that it recognises, but your logs stay your responsibility.

## What is different

| | Development | Everywhere else |
| --- | --- | --- |
| Log | Several lines | One line with structured values |
| Header and body | On | Off |
| Masking | Standard | Strict |
| The same problem again | Logged every time | Logged once in 60 seconds |

"Development" means that `ASPNETCORE_ENVIRONMENT` is `Development`. Staging and test environments count as "everywhere else".

## Let the lines through

Explanations have the category `Kaaranam`.

| Response | Level |
| --- | --- |
| 500 and higher | Warning |
| 400 to 499, and CORS problems | Information |

Many apps log only warnings in production. Then you see the 500s but not the 401s. Allow the category to see both:

```json
{
  "Logging": { "LogLevel": { "Default": "Warning", "Kaaranam": "Information" } }
}
```

To see only the 500s, set it to `Warning`. To see nothing, set `Kaaranam:Output:Log` to `false`.

## Structured values

Each line carries these values, so you can filter and count without reading the text:

| Value | Example |
| --- | --- |
| `RuleId` | `K403.1`, or `KNONE` if no rule matched |
| `Confidence` | `Certain` |
| `StatusCode` | `403` |
| `Method` | `GET` |
| `Route` | `/orders/{id}`: the route pattern, not the address |
| `Why`, `Fix` | The text |
| `LinkedRules` | `KCORS.3`, or empty |
| `TraceId` | The same ID as in your traces and in problem details |
| `Skipped` | How many times the same problem was not logged since the last line. Only there if it happened |
| `Evidence` | Only for `KNONE`: the facts |

Good things to watch:

- **A rule that is new since the last release.** A sudden `K500.1` or `K401.9` is almost always a mistake in the app.
- **`K401.5` and `K401.6` for many callers.** The identity provider or a signing key has changed.
- **`K503.1`.** Your own rate limit refuses requests.

Count `Skipped` too. One line can stand for many requests.

## Built-in logging

Nothing to add. Any provider that keeps structured values, such as the JSON console, works:

```csharp
builder.Logging.AddJsonConsole();
```

If you call `builder.Logging.ClearProviders()`, do it before `AddKaaranam()`. Kaaranam reads some facts from the framework's logs, and `ClearProviders()` removes that listener too.

## Serilog

**Add Serilog as a logging provider**, not with `UseSerilog()` or `AddSerilog()` on the services. Those two replace the whole logging system. Kaaranam then does not see the framework's own events, and some answers become less exact: a wrong parameter gives `K400.10` instead of `K400.1` with its name.

```csharp
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .WriteTo.Console()
    .CreateLogger();

builder.Logging.ClearProviders();
builder.Logging.AddSerilog(Log.Logger);

builder.Services.AddKaaranam();   // after the lines above
```

If you also use `app.UseSerilogRequestLogging()`, it needs one more line, because `UseSerilog()` normally adds it. The type is in the namespace `Serilog.Extensions.Hosting`:

```csharp
builder.Services.AddSingleton(new DiagnosticContext(Log.Logger));
```

This way, the levels in the `Logging` section apply before Serilog's own. Allow `Kaaranam` in both.

In a Serilog text sink, the line looks a little different, because Serilog builds it from the values. The values are the same.

If you keep `UseSerilog()`, Kaaranam still works, with the limits above. It logs a warning at startup that names "framework logs".

## Application Insights

The lines arrive as traces. What you need depends on the version of `Microsoft.ApplicationInsights.AspNetCore`.

**Version 3** keeps only a part of the requests when there are many, and drops the log lines of the others. To keep all log lines:

```csharp
builder.Services.AddApplicationInsightsTelemetry(o => o.EnableTraceBasedLogsSampler = false);
```

This applies to all logs of the app, not only to Kaaranam, and can raise the cost.

**Version 2** sends only warnings and errors, unless you say otherwise:

```json
{
  "Logging": {
    "ApplicationInsights": { "LogLevel": { "Kaaranam": "Information" } }
  }
}
```

The structured values are in `customDimensions`. This query counts the problems of the last day:

```kusto
traces
| where timestamp > ago(1d)
| where customDimensions.CategoryName == "Kaaranam"
| summarize lines = count() by rule = tostring(customDimensions.RuleId), route = tostring(customDimensions.Route)
| order by lines desc
```

## Other settings for production

- **Health checks.** `IgnoredPaths` leaves out whole parts of the app, such as `/health`. It matches complete parts of the path, so `/health` does not match `/healthy`.
- **More or fewer repeats.** `Output.RepeatWindow` sets the time. Zero logs everything.
- **Settings without a new build.** Every option can come from an environment variable, such as `Kaaranam__Masking__Level=Standard`. The app reads them when it starts.
- **Turn it off.** `Kaaranam__Enabled=false`.

## The header and the body

Leave them off in production, unless only people you trust can call the app. An explanation tells a stranger how your app is built. With `Strict`, role names and accepted issuers are hidden, but the kind of the problem is still visible.

If you turn one of them on, Kaaranam logs a warning at startup.

## Behind a proxy or gateway

Kaaranam explains what your app sends. If nginx, IIS or a gateway answers by itself, such as with a 502 or its own 413, your app never saw the request, and there is no line. If callers report an error and you find no line for it, look at the proxy first.
