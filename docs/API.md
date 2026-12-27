# Public API

The shapes below are the contract. Names may be improved before v1.0, with the owner's agreement. After v1.0 they follow semantic versioning.

## Registration

```csharp
builder.Services.AddAuthentication().AddJwtBearer();
builder.Services.AddAuthorization();
builder.Services.AddCors();

builder.Services.AddKaaranam();              // after the lines above
builder.Services.AddKaaranamJwtBearer();     // optional, from Acanthus.Kaaranam.JwtBearer
```

There is no `app.Use…` call.

## Options

| Option | Type | Default |
| --- | --- | --- |
| `Enabled` | bool | `true` |
| `Output.Log` | bool | `true` |
| `Output.ResponseHeader` | bool | Development only |
| `Output.ResponseBody` | bool | Development only |
| `Output.CodeSamples` | bool | Development only |
| `Output.Hints` | bool | `false` |
| `Output.RepeatWindow` | TimeSpan | Zero in Development, otherwise 60 seconds |
| `Masking.Level` | `Off`, `Standard`, `Strict` | Standard in Development, otherwise Strict |
| `Masking.Fields` | list of names | Defaults in `OUTPUT-AND-MASKING.md` |
| `Masking.ClaimTypes` | list of names | Empty |
| `Masking.Patterns` | list of regular expressions | Empty |
| `IgnoredPaths` | list of path prefixes | Empty |
| `IgnoredStatusCodes` | list of codes | Empty |
| `DisabledRules` | list of rule IDs | Empty |

Options that depend on the environment are nullable internally: "not set" means "use the environment's default".

## Order of precedence

1. Environment default
2. The `Kaaranam` configuration section
3. Code passed to `AddKaaranam`

Lists are combined, not replaced. Clearing the default masking names does not turn off secret removal.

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

An unknown rule ID or an invalid pattern causes a startup warning, not an exception.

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
- Text from a custom rule still goes through secret removal.

## Public types

| Type | Purpose |
| --- | --- |
| `KaaranamOptions` and its `Output` and `Masking` parts | Settings |
| `MaskingLevel` | `Off`, `Standard`, `Strict` |
| `IResponseRule` | A custom rule |
| `ResponseEvidence` | Read-only facts: status, method, route, endpoint, exception, authentication, authorization, CORS, binding |
| `Explanation` | Result, with `Certain`, `Likely` and `Hint` factory methods and an optional code sample |
| `Confidence` | `Certain`, `Likely`, `Hint` |

### Approved for 1.0

Every public member of the two packages, approved by the owner on 27 December 2026. Each of them is a promise after 1.0.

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

The extension methods are in the namespace `Microsoft.Extensions.DependencyInjection`, and everything else is in `Kaaranam`. A test keeps this table equal to the code.

`ResponseEvidence` never exposes raw tokens, cookies or bodies. Built-in rules and custom rules use the same interface.

## Packages

Only the NuGet IDs have the prefix `Acanthus`. The projects, assemblies and namespaces are called `Kaaranam`.

| Package | Depends on |
| --- | --- |
| `Acanthus.Kaaranam.AspNetCore` | ASP.NET Core shared framework only |
| `Acanthus.Kaaranam.JwtBearer` | `Acanthus.Kaaranam.AspNetCore` and `Microsoft.AspNetCore.Authentication.JwtBearer` |
