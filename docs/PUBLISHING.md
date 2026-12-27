# Publishing to NuGet

Work from top to bottom. A published version can never be changed or deleted, only hidden ("unlisted"). A mistake needs a new version number.

| What | Name |
| --- | --- |
| Packages | `Acanthus.Kaaranam.AspNetCore` and `Acanthus.Kaaranam.JwtBearer` |
| Version | `1.0.0-rc.1`, set in `Directory.Build.props` for both |
| Repository, projects, assemblies and namespaces | `Kaaranam`, without the prefix |

## 1. Already checked

Checked on 27 December 2026.

- [x] Both IDs are free on nuget.org
- [x] All tests pass on .NET 10 and .NET 11, on Linux and Windows
- [x] Both packages install into new .NET 10 and .NET 11 apps from a local folder, and explain a 401 there
- [x] The packages contain only the assemblies, their XML documentation, the README and the icon
- [x] `Acanthus.Kaaranam.JwtBearer` requires exactly the same version of `Acanthus.Kaaranam.AspNetCore`
- [x] No dependency has a known vulnerability
- [x] MIT licence, project address and source repository are in the package
- [x] The public API is approved, and performance meets the target
- [x] `main` is protected, and both "Test" checks are required

## 2. The owner's nuget.org account

- [ ] Sign in at <https://www.nuget.org> and turn on two-factor authentication.
- [ ] Check who owns the NuGet account `Acanthus`. It already has four packages that start with `Acanthus.Ccf.`. The prefix is not marked as reserved, so publishing is possible. If the account is yours, publish from it. If it is not, choose another prefix, because users would think that the packages belong together.
- [ ] Decide who owns the packages: your own account, or an organization for Acanthus. An organization is better if more people will publish.
- [ ] Optional: reserve the prefix `Acanthus.`, so that nobody else can publish under it. Send the owner name and the prefix to `account@nuget.org`. It is not needed for the first release.
- [ ] Create an API key at <https://www.nuget.org/account/apikeys>: scope "Push new packages and package versions", pattern `Acanthus.Kaaranam.*`, shortest expiry. Never commit it or paste it into a chat.

## 3. The owner's look at the content

- [ ] Look at `icon.png`. It was made while building and is shown next to the package.
- [ ] Read `README.md`. It becomes the page on nuget.org.
- [ ] Check the author name `Acanthus-Dev` and the descriptions in the two project files.
- [ ] Try the sample: `dotnet run --project samples/Kaaranam.Sample --framework net10.0`

## 4. Release change

One pull request, merged just before publishing:

- [ ] `README.md`: change the status line to "release candidate", and remove "Once the package is published:"
- [ ] `CHANGELOG.md`: replace "not published" with the date
- [ ] `Directory.Build.props`: check the version
- [ ] Both checks are green, and the pull request is merged

## 5. Build and look

From a clean and current `main`, so that the package points to a commit on `main`:

```
git switch main
git pull
git status
dotnet test -c Release
dotnet pack src/Kaaranam.AspNetCore -c Release -p:ContinuousIntegrationBuild=true
dotnet pack src/Kaaranam.JwtBearer -c Release -p:ContinuousIntegrationBuild=true
```

- [ ] `git status` shows no changes
- [ ] All tests pass
- [ ] `artifacts/packages` has the two packages with the right version, and no older ones

## 6. Publish

**Only after the owner's go.** The first package must go first, because the second one needs it. Set `NUGET_API_KEY` in your terminal beforehand. In PowerShell, write `$env:NUGET_API_KEY`.

```
dotnet nuget push artifacts/packages/Acanthus.Kaaranam.AspNetCore.1.0.0-rc.1.nupkg --source https://api.nuget.org/v3/index.json --api-key "$NUGET_API_KEY"
dotnet nuget push artifacts/packages/Acanthus.Kaaranam.JwtBearer.1.0.0-rc.1.nupkg --source https://api.nuget.org/v3/index.json --api-key "$NUGET_API_KEY"
```

## 7. Afterwards

- [ ] Wait until nuget.org has checked and listed both packages
- [ ] Look at both pages: README, icon, licence and dependencies
- [ ] Install them into a new app with `dotnet add package Acanthus.Kaaranam.AspNetCore --prerelease`
- [ ] Tag the commit `v1.0.0-rc.1`, and create a GitHub release marked as a pre-release
- [ ] Add a description and topics to the GitHub repository. Both are empty now
- [ ] Delete the API key if you do not need it again soon

If something is wrong, unlist the version on nuget.org and publish `1.0.0-rc.2`.
