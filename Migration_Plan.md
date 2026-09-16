# Migration Plan — .NET Core 3.1 → .NET 8

## Repository Inventory

**Solution:** `dotnet3-migration-demo.slnx` (4 projects)

| Project | Type | Current TFM |
|---|---|---|
| LegacyTaskApp.Domain | classlib | netcoreapp3.1 |
| LegacyTaskApp.Data | classlib (EF Core + MongoDB) | netcoreapp3.1 |
| LegacyTaskApp.Web | ASP.NET Core MVC (Sdk.Web) | netcoreapp3.1 |
| LegacyTaskApp.Tests | xunit test project | netcoreapp3.1 |

**global.json:** pins SDK `3.1.426`, `rollForward: disable`. Only the .NET 8 SDK (8.0.425) is installed on this machine — must be updated.

**DotNetCliToolReference:** none found — nothing to remove.

**Package inventory (before):**
- Web: `Microsoft.AspNetCore.Mvc.NewtonsoftJson` 3.1.*, `Newtonsoft.Json` 13.0.1, `Microsoft.AspNetCore.Identity.UI` 3.1.*
- Data: `Microsoft.EntityFrameworkCore` 3.1.*, `Microsoft.EntityFrameworkCore.SqlServer` 3.1.*, `Microsoft.EntityFrameworkCore.Tools` 3.1.*, `MongoDB.Driver` 2.11.0
- Domain: `Newtonsoft.Json` 13.0.1, `Microsoft.AspNetCore.Identity.EntityFrameworkCore` 3.1.*
- Tests: `xunit` 2.4.1, `xunit.runner.visualstudio` 2.4.3, `Microsoft.EntityFrameworkCore.InMemory` 3.1.*, `Moq` 4.15.2, `Microsoft.NET.Test.Sdk` 16.7.1

**No vendor SOAP adapter packages** — this is a plain ASP.NET Core MVC + EF Core + MongoDB app, so the vendor-specific sections of the migration skill (SOAP registration API, `<VendorConfigLib>`, app.config section types) do not apply.

**Docker/CI:** `docker-compose.yml` only stands up SQL Server + MongoDB for local dev/test — no Dockerfile or CI pipeline builds the app itself. Phase 9 (Dockerfile/Jenkinsfile) is **not applicable**.

**app.config:** none — configuration is `appsettings.json`. Phase 3 (app.config section types) is **not applicable**.

## Checklist

- [x] Phase 0 — Preparation / inventory (this document)
- [x] Phase 1 — Research (`Migration_Research.md`)
- [x] Phase 2 — TFM + package updates in all 4 `.csproj`, `global.json` SDK version
- [x] Phase 3 — Config files — N/A (no app.config)
- [x] Phase 4 — Minimum code changes for .NET 8 compile/runtime correctness
- [x] Phase 5 — `dotnet build` passes
- [x] Phase 6 — Diagnose/fix any unexpected compile errors
- [x] Phase 7 — `dotnet test` passes
- [x] Phase 8 — `Migration_ChangeLog.md` completed
- [x] Phase 9 — CI/CD — N/A (no Dockerfile/Jenkinsfile in this repo)
