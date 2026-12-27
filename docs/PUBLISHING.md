# Publishing to NuGet

Work from top to bottom. A published version can never be changed or deleted, only hidden ("unlisted"). A mistake needs a new version number.

| What | Name |
| --- | --- |
| Packages | `Acanthus.Kaaranam.AspNetCore` and `Acanthus.Kaaranam.JwtBearer` |
| Version | `0.1.0-preview.1`, set in `Directory.Build.props` for both |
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
- [x] The account `Acanthus`, which owns the `Acanthus.Ccf.*` packages, belongs to the owner. Publish from it.
- [x] Create a trusted publishing policy, so that no API key is needed: package owner `Acanthus`, repository owner `Acanthus-Dev`, repository `Kaaranam`, workflow file `release.yml` (the name only, without the folder), environment `nuget`.
- [ ] In GitHub, Settings, Environments: create `nuget`. Add yourself as a required reviewer, and allow only tags with the pattern `v*`.
- [ ] Add the secret `NUGET_USER` to that environment: the nuget.org profile name of the person who made the policy, not the email address.
- [ ] Optional: reserve the prefix `Acanthus.`, so that nobody else can publish under it. Send the owner name and the prefix to `account@nuget.org`.

## 3. The owner's look at the content

- [x] The icon is chosen: "கா", the first letter of காரணம்
- [ ] Read `README.md`. It becomes the page on nuget.org.
- [ ] Check the author name `Acanthus-Dev` and the descriptions in the two project files.
- [ ] Try the sample: `dotnet run --project samples/Kaaranam.Sample --framework net10.0`

## 4. Release change

One pull request, merged just before publishing:

- [x] `README.md`: the status is "preview"
- [x] `CHANGELOG.md`: the version and the date. Correct the date if publishing happens on another day
- [x] `Directory.Build.props`: the version is `0.1.0-preview.1`
- [ ] Both checks are green, and the pull request is merged

## 5. Publish

**Only after the owner's go.** The tag starts the release.

- [ ] In GitHub: Releases, Draft a new release. Create the tag `v0.1.0-preview.1` on `main`, copy the text from `CHANGELOG.md`, mark it as a pre-release, and publish it
- [ ] The `build` job passes. It checks that the tag matches the version and is on `main`, runs all tests and packs both packages
- [ ] Optional: download `packages` from the run and look at them
- [ ] Approve the `publish` job. This is the last point where you can stop

## 6. Afterwards

- [ ] Wait until nuget.org has checked and listed both packages
- [ ] Look at both pages: README, icon, licence and dependencies
- [ ] Install them into a new app with `dotnet add package Acanthus.Kaaranam.AspNetCore --prerelease`
- [ ] Add a description and topics to the GitHub repository. Both are empty now

If something is wrong, unlist the version on nuget.org and publish `0.1.0-preview.2`.

For later versions, change the version and the changelog in a pull request, merge it, and create the matching tag.
