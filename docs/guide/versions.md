# Versions and upgrades

## Which .NET versions

| .NET | Kaaranam |
| --- | --- |
| .NET 11 | Supported |
| .NET 10 | Supported |
| .NET 9 and older | Not supported |

Each .NET version is supported for as long as Microsoft supports it. When that ends, a later minor version of Kaaranam can drop it. The changelog says so.

## Which versions of Kaaranam get fixes

Only the newest one. A fix comes as a new version, not as a change to an old one.

## What the numbers mean

From `1.0.0` on, Kaaranam follows [semantic versioning](https://semver.org/):

| Change | Example | What to expect |
| --- | --- | --- |
| Third number | `1.0.0` to `1.0.1` | Fixes. Safe to update |
| Second number | `1.0.0` to `1.1.0` | New rules and options. Your code keeps working |
| First number | `1.0.0` to `2.0.0` | Code or settings may have to change. The changelog says how |

Versions with a dash, such as `1.0.0-rc.2`, are previews and release candidates. NuGet installs them only with `--prerelease`.

## What you can rely on

Within one first number:

- **Public types and options** are not removed or renamed. [The full list](https://github.com/Acanthus-Dev/Kaaranam/blob/main/docs/API.md#every-public-member)
- **Rule IDs** never change their meaning. An ID that is dropped is not used again.
- **The names of the structured log values** stay, so your queries and alerts keep working.

These can change in any version:

- **The wording** of causes and fixes. Search for the rule ID, not for the text.
- **Which rule explains a response.** A new, more exact rule can take the place of a general one. An alert on `K500.99`, for example, can become quieter because another rule now names the cause.

## Update

Update both packages together. They must have the same version:

```
dotnet add package Acanthus.Kaaranam.AspNetCore
dotnet add package Acanthus.Kaaranam.JwtBearer
```

Then read the [changelog](https://github.com/Acanthus-Dev/Kaaranam/blob/main/CHANGELOG.md), start the app, and look for warnings from Kaaranam at startup.

With central package management, use one property for both:

```xml
<PropertyGroup>
  <KaaranamVersion>1.0.0</KaaranamVersion>
</PropertyGroup>
<ItemGroup>
  <PackageVersion Include="Acanthus.Kaaranam.AspNetCore" Version="$(KaaranamVersion)" />
  <PackageVersion Include="Acanthus.Kaaranam.JwtBearer" Version="$(KaaranamVersion)" />
</ItemGroup>
```

## Update to a new .NET version

The framework itself sometimes answers differently. Between .NET 10 and .NET 11, two differences matter most:

- .NET 10 turns a bad request into a 500 if `UseExceptionHandler()` handles it. .NET 11 keeps the 400. See [K500.11](https://github.com/Acanthus-Dev/Kaaranam/blob/main/docs/rules/K500.11.md)
- .NET 11 blocks forms that are posted from another site, for endpoints that check the antiforgery token. See [K400.7](https://github.com/Acanthus-Dev/Kaaranam/blob/main/docs/rules/K400.7.md)
