# Migration Plan — LegacyTaskApp: .NET Core 3.1 → .NET 8

## 1. Inventory

### Projects / TargetFrameworks
- `LegacyTaskApp.Domain` — `netcoreapp3.1` → `net8.0`
- `LegacyTaskApp.Data` — `netcoreapp3.1` → `net8.0`
- `LegacyTaskApp.Web` (`Microsoft.NET.Sdk.Web`) — `netcoreapp3.1` → `net8.0`
- `LegacyTaskApp.Tests` — `netcoreapp3.1` → `net8.0`

### PackageReference inventory (before)
- **Domain**: none
- **Data**: `Microsoft.EntityFrameworkCore` 3.1.*, `Microsoft.EntityFrameworkCore.SqlServer` 3.1.*, `Microsoft.EntityFrameworkCore.Tools` 3.1.*, `MongoDB.Driver` 2.11.0
- **Web**: `Microsoft.AspNetCore.Mvc.NewtonsoftJson` 3.1.*, `Newtonsoft.Json` 13.0.1, `Microsoft.AspNetCore.Identity.UI` 3.1.*
- **Tests**: `xunit` 2.4.1, `xunit.runner.visualstudio` 2.4.3, `Microsoft.EntityFrameworkCore.InMemory` 3.1.*, `Moq` 4.15.2, `Microsoft.NET.Test.Sdk` 16.7.1

No `<DotNetCliToolReference>` present anywhere. No vendor/SOAP packages (`<VendorSoapCommon>` etc.) — this repo has no dependency on those vendor packages, so the vendor-specific sections of the migration skill (SOAP adapter registration, config client namespace moves, Grpc.Core, Dockerfile.net8/Jenkinsfile branch gating) do not apply.

### CI/CD scan
- `docker-compose.yml` present — only used to spin up SQL Server + MongoDB for local/dev testing, no app image build. No changes needed for .NET 8 (uses vendor DB images, not a .NET runtime image).
- No `Dockerfile`, no `Jenkinsfile`, no `.github/workflows/`, no `azure-pipelines.yml`. Nothing to update for CI/CD.
- `global.json` pins SDK `3.1.426` with `rollForward: disable` → must retarget to an installed .NET 8 SDK.

## 2. Target package versions (from nuget.org, latest stable compatible with net8.0)

| Package | Old | New |
|---|---|---|
| Microsoft.EntityFrameworkCore | 3.1.* | 8.0.31 |
| Microsoft.EntityFrameworkCore.SqlServer | 3.1.* | 8.0.31 |
| Microsoft.EntityFrameworkCore.Tools | 3.1.* | 8.0.31 |
| Microsoft.EntityFrameworkCore.InMemory | 3.1.* | 8.0.31 |
| Microsoft.AspNetCore.Identity.EntityFrameworkCore | 3.1.* | 8.0.31 |
| Microsoft.AspNetCore.Identity.UI | 3.1.* | 8.0.31 |
| Microsoft.AspNetCore.Mvc.NewtonsoftJson | 3.1.* | 8.0.31 |
| Newtonsoft.Json | 13.0.1 | 13.0.4 |
| MongoDB.Driver | 2.11.0 | 2.30.0 (latest 2.x — avoids Driver 3.x breaking API changes to `BsonClassMap`/`Find(FilterDefinition<T>)`) |
| xunit | 2.4.1 | 2.9.3 |
| xunit.runner.visualstudio | 2.4.3 | 2.8.2 (latest 2.x line, matches xunit v2) |
| Microsoft.NET.Test.Sdk | 16.7.1 | 17.14.1 (16.x has no .NET 8 test host support) |
| Moq | 4.15.2 | 4.20.72 |

## 3. Checklist

- [x] Phase 0/1 — Preparation & research (`Migration_Plan.md`, `Migration_Research.md`)
- [x] Phase 2 — Update all 4 `.csproj` TFMs to `net8.0` + bump package versions; update `global.json`
- [x] Phase 3 — Config file changes (no vendor `app.config` section present — N/A)
- [x] Phase 4 — Minimum code changes for .NET 8 compilation/runtime correctness
- [x] Phase 5 — `dotnet restore` + `dotnet build` clean
- [x] Phase 6 — Diagnose/fix any unexpected compiler errors
- [x] Phase 7 — `dotnet test` all green
- [x] Phase 8 — `Migration_ChangeLog.md` complete
- [x] Phase 9 — CI/CD notes (N/A — no Dockerfile/Jenkinsfile in this repo)

## 4. CI/CD Notes

This repository contains no `Dockerfile`, `Jenkinsfile`, or CI pipeline definitions, so Phase 9 of the skill (branch-gated `Dockerfile.net8` / SDK image selection) does not apply here. `docker-compose.yml` only provisions SQL Server and MongoDB containers for local testing and needs no changes for .NET 8.

## 5. Build environment note

The installed .NET 8 SDK (`8.0.425`) cannot parse the repo's `.slnx` (XML) solution file at the MSBuild level. Added a classic `dotnet3-migration-demo.sln` referencing all 4 projects so `dotnet restore`/`build`/`test` succeed; see `Migration_ChangeLog.md` Entry 8.

## 6. Verification results

- `dotnet build dotnet3-migration-demo.sln` → **Build succeeded**, 0 errors, 0 non-locale warnings.
- `dotnet test dotnet3-migration-demo.sln` → **Passed! 94/94 tests.**
