# Kaaranam

**Why did I get this response?** Kaaranam answers that question for every error your ASP.NET Core app sends: the cause, the evidence and the fix.

காரணம் (*kaaranam*) means "reason" in Tamil.

- [The problem](#the-problem)
- [What Kaaranam does](#what-kaaranam-does)
- [Set up](#set-up)
- [Examples](#examples)
- [What it explains](#what-it-explains)
- [Development and production](#development-and-production)
- [Safety and privacy](#safety-and-privacy)
- [Options](#options)
- [Your own rules](#your-own-rules)
- [Performance](#performance)
- [Limits](#limits)
- [More to read](#more-to-read)

## The problem

You call your own API and get this:

```
HTTP/1.1 403 Forbidden
```

The body is empty. The log is empty too. Which role was missing? Was it a role, a claim, or a custom requirement? Did the token arrive at all? The response does not say.

This happens because ASP.NET Core decides many responses before your code runs. Routing, authentication, authorization, model binding, CORS and rate limiting can each end a request, and they say very little about the reason:

| What happens | What ASP.NET Core tells you |
| --- | --- |
| The user does not have the role | `403`, empty body |
| A route constraint such as `{id:int}` is not met | `404`, empty body, the same as for a wrong address |
| The token was issued for another API | `401`, with `The audience '(null)' is invalid` in a header |
| The origin is not in the CORS policy | `200` on the server, and "blocked by CORS policy" in the browser |

In a new project, the log does not help with any of these four. The project template sets `Microsoft.AspNetCore` to `Warning`, and the framework writes its hints at a lower level. If you turn those logs on, you get many lines for each request, and you have to find and combine the right ones yourself.

So you guess, add breakpoints, decode tokens by hand, and search the web for an error with a dozen possible causes.

## What Kaaranam does

ASP.NET Core knows the reason at the moment it decides. Kaaranam collects those facts while the request runs, compares them with more than 50 rules, and writes one explanation:

```
403 GET /reports   K403.1   Certain
Why:  This needs one of these roles: Manager
Fix:  Give the user a role, or change the policy
      builder.Services.AddAuthorization(o =>
          o.AddPolicy("<policy>", p => p.RequireRole("<role>")));
```

| Part | Meaning |
| --- | --- |
| `K403.1` | The rule. Each one has [a page](https://github.com/Acanthus-Dev/Kaaranam/blob/main/docs/rules/README.md) with the cause, the evidence and the fix. IDs never change, so you can search for them |
| `Certain` | The framework reported this exact cause |
| `Likely` | The evidence fits, but another cause is possible. The text then starts with "Probably" |
| `Why` and `Fix` | What happened, and what to change. In Development, often with a code sample |

If no rule matches, Kaaranam says so with `KNONE` in place of a rule ID, and shows the evidence. It does not invent a reason. [How it works](https://github.com/Acanthus-Dev/Kaaranam/blob/main/docs/guide/how-it-works.md)

## Set up

You need .NET 10 or .NET 11.

**1. Install the package**

```
dotnet add package Acanthus.Kaaranam.AspNetCore
```

If your app uses JWT bearer tokens, add this one too. It explains expired tokens, wrong audiences, wrong issuers and signature problems:

```
dotnet add package Acanthus.Kaaranam.JwtBearer
```

Both packages must have the same version, so always update them together.

**2. Register it**

Put it after your calls to `AddAuthentication`, `AddAuthorization`, `AddCors` and `AddControllers`:

```csharp
builder.Services.AddKaaranam();
builder.Services.AddKaaranamJwtBearer(); // only with the JwtBearer package
```

There is no `app.Use…` call.

If your Minimal APIs return `Results.Problem` or `Results.ValidationProblem`, also add this line:

```csharp
builder.Services.AddProblemDetails();
```

Without it, ASP.NET Core writes those bodies in a way that Kaaranam cannot see. The log and the header still work, but the body has no `kaaranam` field, and a validation error gives `K400.10` instead of `K400.5` with the field names. Kaaranam does not add the line for you, because it changes your app's responses, for example with a `traceId`. Controllers do not need it.

**3. Run your app**

Send a request that fails, and read the explanation in the console. In Development it is also in the response.

If you do not see it, check your log settings. Explanations of 4xx responses have the level `Information`, in the category `Kaaranam`:

```json
{
  "Logging": { "LogLevel": { "Default": "Warning", "Kaaranam": "Information" } }
}
```

If that is not it, look at [Troubleshooting](https://github.com/Acanthus-Dev/Kaaranam/blob/main/docs/guide/troubleshooting.md).

## Examples

These come from the [sample app](https://github.com/Acanthus-Dev/Kaaranam/blob/main/samples/Kaaranam.Sample/Program.cs), running in Development.

**401: the token is for another API**

```
401 GET /reports   K401.4   Certain
Why:  The token is for another audience; this app accepts http://localhost
Fix:  Request a token for this API, or correct ValidAudience
```

**404: the address is right, the value is not**

```
404 GET /o***   K404.2   Certain
Why:  The path fits /orders/{id:int}, but the value of id does not meet int
Fix:  Send a valid value, or change the constraint
```

The path is partly hidden, because paths can contain personal data.

**400: one field in the JSON is wrong**

```
400 POST /orders   K400.3   Certain
Why:  The JSON body is invalid at $.quantity
Fix:  Correct that field's type or the JSON syntax
```

**200, but the browser reports a CORS error**

```
200 GET /   KCORS.1   Certain
Why:  Origin https://admin.example is not in the CORS policy, so the browser blocks the response
Fix:  Add that exact origin, with scheme and port and no trailing slash
```

**500: a service is not registered**

```
500 GET /broken   K500.1   Certain
Why:  IReportStore is not registered; it is needed by GET /broken
Fix:  builder.Services.AddScoped<IReportStore, …>()
```

To try them yourself:

```
git clone https://github.com/Acanthus-Dev/Kaaranam
cd Kaaranam
dotnet run --project samples/Kaaranam.Sample --framework net10.0
```

The first lines of the sample's `Program.cs` list the addresses to open.

## What it explains

It works with controllers, Minimal APIs, MVC and Razor Pages.

| You see | It can tell you |
| --- | --- |
| 400 | The parameter or JSON field that was wrong, failed validation, a missing antiforgery token, or a host name that is not allowed |
| 401 | That no credentials arrived, or a wrong scheme. With the JwtBearer package: an expired token, a wrong audience, issuer or signature |
| 403 | The role, claim or requirement that was not met |
| 404 | No matching route, a failed route constraint, or an endpoint that did not find the item |
| 405, 406, 413, 415 | The allowed methods, the accepted types, or the size limit that was reached |
| 500 | The root cause, such as a missing service, a JSON cycle, a `DbContext` used twice at once, or a non-UTC date for PostgreSQL |
| 503 | That your own rate limiter or health check sent it |
| 504 | That your own request timeout ended the request, not the endpoint |
| "Blocked by CORS policy" | The origin, method or header to add, or the real error hidden behind it |

[All rules](https://github.com/Acanthus-Dev/Kaaranam/blob/main/docs/rules/README.md)

## Development and production

The defaults follow the environment:

| | Development | Everywhere else |
| --- | --- | --- |
| Log | Several lines, with a code sample | One structured line |
| `X-Kaaranam` response header | On | Off |
| `kaaranam` field in the response body | On | Off |
| Masking | Standard | Strict |
| The same problem on the same route | Logged every time | Logged once in 60 seconds |

In Development, the response itself carries the explanation:

```
HTTP/1.1 403 Forbidden
Content-Type: application/problem+json
X-Kaaranam: K403.1

{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.4",
  "title": "Forbidden",
  "status": 403,
  "kaaranam": {
    "rule": "K403.1",
    "confidence": "certain",
    "why": "This needs one of these roles: Manager",
    "fix": "Give the user a role, or change the policy",
    "linked": []
  }
}
```

Only an empty error response gets a new body, and problem details get an extra field. For `Results.Problem` in Minimal APIs, that needs `AddProblemDetails()`. Any other body stays as it is.

In production, the same request gives one log line. It does not name the role, and the caller sees nothing extra:

```
403 GET /reports K403.1 Certain. Why: This needs a role that the user does not have. Fix: Give the user a role, or change the policy. TraceId: …
```

The line has structured values such as `RuleId`, `StatusCode`, `Route` and `TraceId`, so you can filter and count by them in your log system.

**With Serilog, one thing is different.** Add it as a logging provider and not with `UseSerilog()`, so that Kaaranam can see the framework's own events. [Production](https://github.com/Acanthus-Dev/Kaaranam/blob/main/docs/guide/production.md) shows how, and also covers Application Insights.

## Safety and privacy

- **It does not change your app.** Status codes, redirects, decisions and existing bodies stay the same. Exceptions are rethrown unchanged.
- **It does not break requests.** An error inside Kaaranam is caught and logged, and the request continues.
- **It hides the secrets it recognises.** Tokens, cookies, passwords, private keys and connection string secrets are hidden at every masking level, also inside exception messages.
- **It does not read request bodies.**
- **It keeps everything in your app.** Nothing is sent to any external service, and evidence is dropped when the request ends.

There are three masking levels:

| Level | Secrets | Personal data and submitted values | Configuration, such as role names |
| --- | --- | --- | --- |
| `Strict` | Hidden | Hidden | Hidden |
| `Standard` | Hidden | Partly hidden | Shown |
| `Off` | Hidden | Shown | Shown |

**Your logs stay your responsibility.** Kaaranam recognises secrets by their form or by the name next to them. It cannot recognise every secret, such as a key in the middle of a sentence. With `Standard` and `Off`, the text of exceptions is shown, and it can also contain personal data. Keep `Strict` wherever real data is used, and keep secrets out of your own exception messages. [What to check before production](https://github.com/Acanthus-Dev/Kaaranam/blob/main/SECURITY.md#your-part)

## Options

Every default can be changed in code:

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

`MaskingLevel` is in the namespace `Kaaranam`. The same settings can be in `appsettings.json`:

```json
{
  "Kaaranam": {
    "Output": { "ResponseBody": false },
    "Masking": { "Level": "Strict", "Fields": [ "employeeCode" ] },
    "IgnoredPaths": [ "/health" ]
  }
}
```

If you turn on the header or the body outside Development, your callers can see the explanations. Kaaranam logs a warning about that at startup.

[All options](https://github.com/Acanthus-Dev/Kaaranam/blob/main/docs/API.md#options)

## Your own rules

Your app has its own reasons for an error. Add a rule for them:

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

```
402 GET /licence   ACME402.1   Certain
Why:  The customer's licence has expired
Fix:  Renew it in the admin portal
```

## Performance

In our measurements, Kaaranam adds 1 to 2.3 µs and about 1.1 KB to a successful request, and 4 to 8 µs to a failing one. [How this was measured](https://github.com/Acanthus-Dev/Kaaranam/blob/main/docs/BENCHMARKS.md)

## Limits

- There are no rules for Blazor, SignalR and gRPC. They keep working as before.
- Responses that IIS, nginx or a gateway creates never reach your app, so Kaaranam cannot explain them.
- Outgoing `HttpClient` calls are not covered yet.
- Native AOT and trimming are not supported.

## More to read

| Page | What it answers |
| --- | --- |
| [How it works](https://github.com/Acanthus-Dev/Kaaranam/blob/main/docs/guide/how-it-works.md) | How to read an explanation, what `Certain` and `Likely` mean, 401 or 403, and CORS |
| [Production](https://github.com/Acanthus-Dev/Kaaranam/blob/main/docs/guide/production.md) | Log levels, structured values, Serilog and Application Insights |
| [Troubleshooting](https://github.com/Acanthus-Dev/Kaaranam/blob/main/docs/guide/troubleshooting.md) | Nothing appears, or a warning at startup |
| [Versions and upgrades](https://github.com/Acanthus-Dev/Kaaranam/blob/main/docs/guide/versions.md) | Which .NET versions, what a new version can change, and how to update |
| [Rules](https://github.com/Acanthus-Dev/Kaaranam/blob/main/docs/rules/README.md) | One page for each rule, with its output |
| [API](https://github.com/Acanthus-Dev/Kaaranam/blob/main/docs/API.md) | Every option, and custom rules |
| [Output and masking](https://github.com/Acanthus-Dev/Kaaranam/blob/main/docs/OUTPUT-AND-MASKING.md) | The exact formats, and what is hidden |

## Feedback

Did you get a wrong explanation, or none? Please [open an issue](https://github.com/Acanthus-Dev/Kaaranam/issues) with the rule ID and the status code. Remove private data first.

If Kaaranam ever shows a secret, please report it privately. The [security policy](https://github.com/Acanthus-Dev/Kaaranam/blob/main/SECURITY.md) says how.

Pull requests are welcome too. [How to contribute](https://github.com/Acanthus-Dev/Kaaranam/blob/main/CONTRIBUTING.md)

## Licence

[MIT](https://github.com/Acanthus-Dev/Kaaranam/blob/main/LICENSE)
