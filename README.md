# Kaaranam

**Why did I get this response?** Kaaranam tells you, for ASP.NET Core.

> Status: in planning. There is no package to install yet.

காரணம் (*kaaranam*) means "reason" in Tamil. The package explains why your app sent a 400, 401, 403, 404, 500 or a CORS error, and how to fix it.

```
403 GET /reports   K403.1   Certain
Why:  this needs one of these roles: Manager
Fix:  give the user a role, or change the policy
```

## Set up

```csharp
// after AddAuthentication, AddAuthorization and AddCors
builder.Services.AddKaaranam();
```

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

Audience, issuer and expiry details need the optional `Kaaranam.JwtBearer` package.

## Safe by default

- It never changes a status code or a decision.
- Tokens, cookies and passwords are always hidden.
- Outside Development, explanations go to your logs only, unless you choose otherwise.
- Nothing is sent to any external service.

## Requirements

.NET 10 or .NET 11.

## Licence

MIT
