# Versioning and compatibility

FreePdf follows [Semantic Versioning 2.0](https://semver.org/). All packages in this repository ship together with the same version.

| Change | Version bump |
|---|---|
| Bug fix, no API change | patch (1.2.**3**) |
| New API, new target framework, new engine feature | minor (1.**3**.0) |
| Removed/changed public API, dropped target framework, native engine upgrade that changes output | major (**2**.0.0) |

`0.x` releases are pre-1.0: minor versions may break the API.

## Where the version lives

- `Directory.Build.props` → `VersionPrefix`. CI adds `-ci.<run>` for prerelease builds.
- `AssemblyVersion` changes only on a major release (`1.0.0.0`, `2.0.0.0`, …), so .NET Framework apps don't need new binding redirects for minor and patch updates. It is `0.0.0.0` during 0.x.

## Releasing to NuGet

The packages are published to nuget.org by `.github/workflows/release.yml` when a version tag is pushed.

**Once:**
1. Sign in to nuget.org. Under *Account → API keys*, create a key with the scope **Push new packages and package versions** and the glob pattern `FreePdf*`.
2. In GitHub, save it as the repository secret `NUGET_API_KEY` (*Settings → Secrets and variables → Actions*).
3. Optional, recommended: reserve the `FreePdf` ID prefix on nuget.org (contact NuGet support), so packages that start with `FreePdf.` show a verified tick and nobody else can use the prefix.

**For each release:**
1. Set `VersionPrefix` in `Directory.Build.props` to the new version.
2. Move the *Unreleased* notes in `CHANGELOG.md` under a heading for that version, then commit.
3. Tag the release and push the tag:
   ```bash
   git tag v0.1.0 && git push origin v0.1.0                    # a release
   git tag v0.2.0-preview.1 && git push origin v0.2.0-preview.1  # a prerelease
   ```

The workflow then:
- checks that the tag matches `VersionPrefix`;
- builds and runs the tests;
- packs all 8 packages with symbols (`.snupkg`) and Source Link;
- pushes them to nuget.org;
- creates a GitHub release with the packages attached.

A tag with a suffix such as `-preview.1` is published as a prerelease.

Every push to `main` also packs `-ci.<run>` prerelease packages in CI and keeps them as a build artifact. They are not published.

## How compatibility is enforced

1. **Package validation** (`EnablePackageValidation`) runs on every `dotnet pack` and checks that every target framework in a package exposes a compatible API.
2. **From 1.0.0:** set `PackageValidationBaselineVersion` to the last released version in `Directory.Build.props`. Pack then fails on any binary-breaking change compared with that release.
3. **Recommended at 1.0.0:** add `Microsoft.CodeAnalysis.PublicApiAnalyzers` with `PublicAPI.Shipped.txt`/`PublicAPI.Unshipped.txt` per project. This makes every public API change visible in code review.

## Rules for the public API

- No SkiaSharp or `FreePdf.Parsing` types in `FreePdf.Core`. The core uses `PdfSize` and `PdfColor`, so the renderer and engine can change without breaking callers. SkiaSharp types appear only in `FreePdf.Skia`.
- Add overloads or optional parameters on **new** overloads. Don't add parameters to existing methods, because that breaks binary compatibility.
- Option types (`RenderOptions`, `PdfLoadOptions`, `FreePdfOptions`) are classes with settable properties, so new options are additive.
- New interface members are breaking. Extend through new interfaces (for example `IPdfEngine2`) or extension methods.

## Deprecation

1. Mark the member `[Obsolete("Use X instead.")]` in a minor release and note it in `CHANGELOG.md`.
2. Keep it for at least one further minor release.
3. Remove it in the next major release.

## Target frameworks

- Current: `netstandard2.0` (covers .NET Framework 4.6.1+, Mono, Xamarin, Unity), `net462` (so .NET Framework apps, including ASP.NET Web Forms and MVC 5, get the native-asset build targets), `net8.0` and `net10.0`. `FreePdf.AspNetCore` and `FreePdf.Blazor` target `net8.0` and `net10.0`.
- The repository builds with the .NET 10 SDK (`global.json`).
- New .NET LTS releases are added in a minor release. A framework is dropped only in a major release, and no earlier than when Microsoft ends its support.

## `FreePdf.Parsing`

`FreePdf.Parsing` is public so that advanced users can read objects and content streams directly. Until 1.0 its API may change in any minor release. From 1.0 it follows the same rules as the other packages.

The same applies to `FreePdf.Layout` and `FreePdf.Documents` output. The API follows SemVer, but exact positions and the look of the built-in invoice and letter designs may improve in minor releases. Calculated totals (`CalculateTotals`) are part of the contract and change only in a major release. If a document must stay identical (for archived invoices, for example), pin the package version.

Rendering output is not part of the compatibility contract. A fix that makes a page look more like the PDF specification says it should can ship in a patch release.

## Dependencies

SkiaSharp versions are pinned in `Directory.Packages.props`. Patch updates are fine in any release. An update that changes rendering output noticeably is called out in the changelog, and if it breaks behaviour it waits for a major release.
