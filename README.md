# Kaaranam

**Why did I get this response?** Kaaranam tells you, for ASP.NET Core.

> Status: release candidate, not on NuGet yet. To try it now, clone the repository and run the sample below.

காரணம் (*kaaranam*) means "reason" in Tamil. The package explains why your app sent a 400, 401, 403, 404, 500 or a CORS error, and how to fix it.

```
403 GET /reports   K403.1   Certain
Why:  This needs one of these roles: Manager
Fix:  Give the user a role, or change the policy
      builder.Services.AddAuthorization(o =>
          o.AddPolicy("<policy>", p => p.RequireRole("<role>")));
```

## Set up

Once the package is published:

```
dotnet add package Acanthus.Kaaranam.AspNetCore --prerelease
dotnet add package Acanthus.Kaaranam.JwtBearer --prerelease
```

The second package is optional. It explains JWT problems.

```csharp
// after AddAuthentication, AddAuthorization, AddCors and AddControllers
builder.Services.AddKaaranam();
builder.Services.AddKaaranamJwtBearer(); // optional, from Acanthus.Kaaranam.JwtBearer
```

There is no `app.Use…` call. Run your app, and read the explanations in the console. In Development they are also in the response: the rule ID in the `X-Kaaranam` header, and a `kaaranam` field in problem details.

## Try the sample

```
git clone https://github.com/Acanthus-Dev/Kaaranam
cd Kaaranam
dotnet run --project samples/Kaaranam.Sample --framework net10.0
```

The first lines of `samples/Kaaranam.Sample/Program.cs` list the addresses to open.

## What it explains

| You see | It can tell you |
| --- | --- |
| 400 with an empty body | Which parameter or JSON field was wrong |
| 401 with a valid-looking token | Wrong scheme, audience, issuer, or an expired token |
| 403 | The role or claim that is missing |
| 404 | No route, a failed route constraint, or an item that was not found |
| 503 | That your own rate limiter sent it |
| "Blocked by CORS policy" | The origin to add, or the real error hidden behind it |
| 500 | The root cause, such as a service that is not registered |

Audience, issuer and expiry details need the optional `Acanthus.Kaaranam.JwtBearer` package.

Each explanation has a rule ID. [One page per rule](https://github.com/Acanthus-Dev/Kaaranam/blob/main/docs/rules/README.md) describes the cause, the evidence and the fix. "Certain" means that the framework reported this exact cause. "Likely" means that another cause is possible.

## Options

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

`MaskingLevel` is in the namespace `Kaaranam`. The same settings can be in the `Kaaranam` section of `appsettings.json`. [All options](https://github.com/Acanthus-Dev/Kaaranam/blob/main/docs/API.md#options)

## Your own rules

```csharp
builder.Services.AddKaaranamRule<LicenceExpiredRule>();

public sealed class LicenceExpiredRule : IResponseRule
{
    public string Id => "ACME402.1";

    public Explanation? Explain(ResponseEvidence evidence) =>
        evidence.StatusCode == 402 && evidence.EndpointRan
            ? Explanation.Certain(why: "The customer's licence has expired", fix: "Renew it in the admin portal")
            : null;
}
```

## Safe by default

- It never changes a status code or a decision.
- Tokens, cookies and passwords are always hidden.
- Outside Development, explanations go to your logs only, unless you choose otherwise.
- Nothing is sent to any external service.
- An error inside Kaaranam is logged once, and never reaches your app.

## Requirements

.NET 10 or .NET 11.

## Licence

MIT
