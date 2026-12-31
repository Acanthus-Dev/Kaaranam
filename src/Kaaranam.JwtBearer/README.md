# Kaaranam for JWT bearer tokens

**Why was this token rejected?** This package adds that answer to [Kaaranam](https://www.nuget.org/packages/Acanthus.Kaaranam.AspNetCore), which explains every error that your ASP.NET Core app sends.

```
401 GET /orders   K401.4   Certain
Why:  The token is for another audience; this app accepts orders-api
Fix:  Request a token for this API, or correct ValidAudience
      .AddJwtBearer(o =>
          o.TokenValidationParameters.ValidAudience = "<this-api>");
```

## Set up

You need .NET 10 or .NET 11, and an app that uses `AddJwtBearer()`.

```
dotnet add package Acanthus.Kaaranam.AspNetCore
dotnet add package Acanthus.Kaaranam.JwtBearer
```

Both packages must have the same version, so always update them together.

Register both, after your calls to `AddAuthentication`, `AddAuthorization`, `AddCors` and `AddControllers`:

```csharp
builder.Services.AddKaaranam();
builder.Services.AddKaaranamJwtBearer();
```

There is no `app.Use…` call. Send a request with a wrong token, and read the explanation in the console. In Development it is also in the response.

## What it explains

| Rule | Meaning |
| --- | --- |
| [K401.3](https://github.com/Acanthus-Dev/Kaaranam/blob/main/docs/rules/K401.3.md) | The token expired, or is not valid yet |
| [K401.4](https://github.com/Acanthus-Dev/Kaaranam/blob/main/docs/rules/K401.4.md) | The token is for another audience |
| [K401.5](https://github.com/Acanthus-Dev/Kaaranam/blob/main/docs/rules/K401.5.md) | The token has another issuer |
| [K401.6](https://github.com/Acanthus-Dev/Kaaranam/blob/main/docs/rules/K401.6.md) | The token's signature is not valid |
| [K401.7](https://github.com/Acanthus-Dev/Kaaranam/blob/main/docs/rules/K401.7.md) | The identity provider's settings could not be loaded |

Without this package, a rejected token gives the general rule [K401.11](https://github.com/Acanthus-Dev/Kaaranam/blob/main/docs/rules/K401.11.md). All other rules, such as a missing token or a missing role, are in the main package.

## Safety

The token itself is never shown or logged, at any masking level. Outside Development, the output also leaves out the issuer and the audience.

Your logs stay your responsibility. [What to check before production](https://github.com/Acanthus-Dev/Kaaranam/blob/main/SECURITY.md#your-part)

## More

- [Kaaranam's README](https://github.com/Acanthus-Dev/Kaaranam/blob/main/README.md): options, production and your own rules
- [Report a wrong explanation](https://github.com/Acanthus-Dev/Kaaranam/issues)
- [MIT licence](https://github.com/Acanthus-Dev/Kaaranam/blob/main/LICENSE)
