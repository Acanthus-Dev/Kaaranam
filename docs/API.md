# API

Everything that you can call or set. For a first start, see [Set up](../README.md#set-up).

## Registration

```csharp
builder.Services.AddAuthentication().AddJwtBearer();
builder.Services.AddAuthorization();
builder.Services.AddCors();

builder.Services.AddKaaranam();              // after the lines above
builder.Services.AddKaaranamJwtBearer();     // optional, from Acanthus.Kaaranam.JwtBearer
```

There is no `app.Use…` call. The order matters: Kaaranam attaches itself to services that are already there. If something is registered too late, a warning at startup names it.

## Options

| Option | Type | Default | What it does |
| --- | --- | --- | --- |
| `Enabled` | bool | `true` | Turns Kaaranam on or off |
| `Output.Log` | bool | `true` | Writes explanations to the log |
| `Output.ResponseHeader` | bool | Development only | Adds the `X-Kaaranam` header with the rule ID |
| `Output.ResponseBody` | bool | Development only | Adds the explanation to the response body. [When exactly](OUTPUT-AND-MASKING.md#response-body) |
| `Output.CodeSamples` | bool | Development only | Adds a code sample to the log |
| `Output.Hints` | bool | `false` | Shows notes about responses that are unusual, but may be intended |
| `Output.RepeatWindow` | TimeSpan | Zero in Development, otherwise 60 seconds | The same problem is logged once in this time. Zero logs all of them |
| `Masking.Level` | `Off`, `Standard`, `Strict` | Standard in Development, otherwise Strict | How much is hidden. [The levels](OUTPUT-AND-MASKING.md#masking-levels) |
| `Masking.Fields` | list of names | [The built-in names](OUTPUT-AND-MASKING.md#what-is-always-removed) | More field names whose values are secret |
| `Masking.ClaimTypes` | list of names | Empty | Claim types whose values are always hidden |
| `Masking.Patterns` | list of regular expressions | Empty | More text to hide |
| `IgnoredPaths` | list of path prefixes | Empty | Paths that Kaaranam leaves alone, such as `/health` and everything below it |
| `IgnoredStatusCodes` | list of codes | Empty | Status codes that are never explained |
| `DisabledRules` | list of rule IDs | Empty | Rules that must not run |

"Development" is the environment name that ASP.NET Core uses. Staging and production both count as "otherwise". The settings are read once, when the app starts.

### Where to set them

Later places win:

1. The default for the environment
2. The `Kaaranam` section of the app's configuration: `appsettings.json`, environment variables and so on
3. Code passed to `AddKaaranam`

Lists are combined, not replaced. Removing the built-in names from `Masking.Fields` does not show those values.

```csharp
builder.Services.AddKaaranam(options =>
{
    options.Output.ResponseHeader = true;
    options.Masking.Level = MaskingLevel.Strict;
    options.Masking.Fields.Add("employeeCode");
    options.IgnoredPaths.Add("/health");
    options.DisabledRules.Add("K400.10");
});
```

```json
{
  "Kaaranam": {
    "Output": { "ResponseBody": false },
    "Masking": { "Level": "Strict", "Fields": [ "employeeCode" ] },
    "IgnoredPaths": [ "/health" ]
  }
}
```

As environment variables, the names have two underscores: `Kaaranam__Masking__Level=Strict`. A time is written as `hours:minutes:seconds`, such as `00:01:00` for `Output.RepeatWindow`.

An unknown rule ID or an invalid value causes a warning at startup, not an exception.

## Custom rules

```csharp
builder.Services.AddKaaranamRule<LicenceExpiredRule>();

public sealed class LicenceExpiredRule : IResponseRule
{
    public string Id => "ACME402.1";

    public Explanation? Explain(ResponseEvidence evidence) =>
        evidence.StatusCode == 402 && evidence.Exception is LicenceExpiredException
            ? Explanation.Certain(
                why: "The customer's licence has expired",
                fix: "Renew it in the admin portal")
            : null;
}
```

- Rules are singletons, run synchronously, and must not do I/O.
- A rule that throws is skipped for that request. The error is logged once per rule.
- IDs starting with `K` followed by a digit, `KCORS`, `KAPP` or `KNONE` are reserved. Using one causes a startup warning, and the rule is not added.
- Secrets are removed from the text of a custom rule too. Do not put personal data in it: Kaaranam cannot know what is personal in your own text.

### What a rule can see

`ResponseEvidence` is read-only:

| Member | Meaning |
| --- | --- |
| `StatusCode` | The status code of the response |
| `Method` | The request method |
| `Path` | The path, without the query string. It can contain personal data |
| `RoutePattern` | The pattern of the matched route, such as `/orders/{id}`, or null |
| `EndpointName` | The display name of the matched endpoint, or null |
| `EndpointRan` | Whether the endpoint was run. False if something stopped the request before it |
| `Exception` | The exception behind the response, or null. Its message can contain secrets |
| `AuthenticationSchemes` | The sign-in schemes that ran |
| `AuthenticationFailed` | Whether a scheme found credentials and rejected them |
| `Challenged` | Whether the caller was asked to sign in |
| `Forbidden` | Whether authorization refused a caller who is signed in |
| `FailedRequirements` | The authorization requirements that were not met |
| `Origin` | The `Origin` header of the request, or null |
| `OriginAllowed` | Whether the CORS policy allows that origin. Null if CORS did not run |
| `BindingFailure` | The framework's name for a binding error, such as `ParameterBindingFailed`, or null |

It never has raw tokens, cookies or bodies.

### What a rule can answer

| Method | Use it when |
| --- | --- |
| `Explanation.Certain(why, fix)` | The evidence leaves no other cause |
| `Explanation.Likely(why, fix)` | Another cause is possible |
| `Explanation.Hint(why, fix)` | It is only worth a look. Shown if `Output.Hints` is on |
| `null` | The rule does not fit |

A code sample is an optional third argument.

A custom rule wins against a built-in rule if both are equally sure. For a successful response, only a hint counts, and only if `Output.Hints` is on.

## Every public member

| Type | Members |
| --- | --- |
| `KaaranamServiceCollectionExtensions` | `AddKaaranam(Action<KaaranamOptions>? configure = null)`, `AddKaaranamRule<TRule>()` |
| `KaaranamJwtBearerExtensions` | `AddKaaranamJwtBearer()` |
| `KaaranamOptions` | `Enabled`, `Output`, `Masking`, `IgnoredPaths`, `IgnoredStatusCodes`, `DisabledRules` |
| `KaaranamOutputOptions` | `Log`, `ResponseHeader`, `ResponseBody`, `CodeSamples`, `Hints`, `RepeatWindow` |
| `KaaranamMaskingOptions` | `Level`, `Fields`, `ClaimTypes`, `Patterns` |
| `MaskingLevel` | `Off`, `Standard`, `Strict` |
| `Confidence` | `Certain`, `Likely`, `Hint` |
| `IResponseRule` | `Id`, `Explain(ResponseEvidence)` |
| `Explanation` | `Certain(…)`, `Likely(…)`, `Hint(…)`, `Confidence`, `Why`, `Fix`, `CodeSample` |
| `ResponseEvidence` | `StatusCode`, `Method`, `Path`, `RoutePattern`, `EndpointName`, `EndpointRan`, `Exception`, `AuthenticationSchemes`, `AuthenticationFailed`, `Challenged`, `Forbidden`, `FailedRequirements`, `Origin`, `OriginAllowed`, `BindingFailure` |

The extension methods are in the namespace `Microsoft.Extensions.DependencyInjection`, and everything else is in `Kaaranam`. From `1.0.0` on, nothing in this table is removed or renamed before `2.0.0`.

## Packages

Only the NuGet IDs have the prefix `Acanthus`. The projects, assemblies and namespaces are called `Kaaranam`.

| Package | Depends on |
| --- | --- |
| `Acanthus.Kaaranam.AspNetCore` | ASP.NET Core shared framework only |
| `Acanthus.Kaaranam.JwtBearer` | `Acanthus.Kaaranam.AspNetCore` and `Microsoft.AspNetCore.Authentication.JwtBearer` |
