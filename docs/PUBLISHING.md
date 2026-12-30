# Publishing to NuGet

A published version can never be changed or deleted, only hidden ("unlisted"). A mistake needs a new version number. The README is part of the package, so the page on nuget.org also changes only with a new version.

| What | Name |
| --- | --- |
| Packages | `Acanthus.Kaaranam.AspNetCore` and `Acanthus.Kaaranam.JwtBearer`, always with the same version |
| Version | Set once in `Directory.Build.props` |
| Tag | `v` and the version, such as `v0.1.0-preview.2` |
| Repository, projects, assemblies and namespaces | `Kaaranam`, without the prefix |

## Published versions

| Version | Date |
| --- | --- |
| `0.1.0-preview.1` | 27 December 2026 |
| `0.1.0-preview.2` | 27 December 2026 |
| `0.1.0-preview.3` | 29 December 2026 |
| `1.0.0-rc.1` | 30 December 2026 |
| `1.0.0-rc.2` | 30 December 2026 |

## Publish a version

**Only after the owner's go.** The tag starts the release.

1. In one pull request, set the version in `Directory.Build.props`, and add the version, the date and the changes to `CHANGELOG.md`.
2. Merge it when both checks are green.
3. In GitHub: Releases, Draft a new release. Create the tag on `main`, copy the text from `CHANGELOG.md`, mark a preview or a release candidate as a pre-release, and publish it.
4. Wait for the `build` job of the Release workflow. It checks that the tag matches the version and is on `main`, runs all tests, and packs both packages.
5. Approve the `publish` job. This is the last point where you can stop.
6. Wait until nuget.org has checked both packages. Until then they are shown as unlisted. This can take from a few minutes to an hour.
7. Install both into a new app with `dotnet add package`. If that reports a package downgrade, NuGet has listed only one of them so far: wait a few minutes. Then look at both pages on nuget.org.
8. Add the version to the table above in the next pull request.

If something is wrong, unlist the version on nuget.org and publish the next one.

## How it is set up

Publishing uses NuGet trusted publishing. No API key is stored.

| Where | Setting |
| --- | --- |
| nuget.org, account `Acanthus` | Trusted publishing policy: repository owner `Acanthus-Dev`, repository `Kaaranam`, workflow file `release.yml`, environment `nuget` |
| GitHub environment `nuget` | A required reviewer, only tags with the pattern `v*`, and the secret `NUGET_USER`: the nuget.org profile name of the person who made the policy |
| Workflow | `.github/workflows/release.yml` |

Do not rename the workflow file or the environment without changing the policy.

Optional: reserve the prefix `Acanthus.`, so that nobody else can publish under it. Send the owner name and the prefix to `account@nuget.org`.
