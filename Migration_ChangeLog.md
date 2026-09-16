# Migration ChangeLog — .NET Core 3.1 → .NET 8

## Entry 1 — Target Framework bump (all projects)
**File:** `LegacyTaskApp.Domain/LegacyTaskApp.Domain.csproj`, `LegacyTaskApp.Data/LegacyTaskApp.Data.csproj`, `LegacyTaskApp.Web/LegacyTaskApp.Web.csproj`, `LegacyTaskApp.Tests/LegacyTaskApp.Tests.csproj`
**Change:** `<TargetFramework>netcoreapp3.1</TargetFramework>` → `<TargetFramework>net8.0</TargetFramework>`
**Reason:** Direct one-step upgrade from .NET Core 3.1 to .NET 8; no intermediate TFMs needed.

## Entry 2 — EF Core / Identity package bumps
**File:** `LegacyTaskApp.Data/LegacyTaskApp.Data.csproj`, `LegacyTaskApp.Domain/LegacyTaskApp.Domain.csproj`
**Change:** `Microsoft.EntityFrameworkCore`, `Microsoft.EntityFrameworkCore.SqlServer`, `Microsoft.EntityFrameworkCore.Tools`, `Microsoft.AspNetCore.Identity.EntityFrameworkCore` bumped `3.1.*` → `8.0.31`
**Reason:** 3.1.x builds of these packages target `netcoreapp3.1` only; `8.0.31` is the latest stable release in the 8.x line and is required for the `net8.0` TFM.

## Entry 3 — Web-tier package bumps
**File:** `LegacyTaskApp.Web/LegacyTaskApp.Web.csproj`
**Change:** `Microsoft.AspNetCore.Mvc.NewtonsoftJson` and `Microsoft.AspNetCore.Identity.UI` `3.1.*` → `8.0.31`; `Newtonsoft.Json` `13.0.1` → `13.0.4`
**Reason:** Same TFM-alignment requirement as Entry 2. `Newtonsoft.Json` versions independently of the ASP.NET Core release train; bumped to latest stable patch. The global Newtonsoft formatter (`AddNewtonsoftJson()`) is kept rather than migrated to System.Text.Json, since `TaskSummaryModel` relies on `[JsonProperty]`/`[JsonIgnore]`/`[JsonConverter(typeof(StringEnumConverter))]` attributes that STJ does not honor without a rewrite — out of scope for a runtime migration.

## Entry 4 — MongoDB.Driver bump (stayed on 2.x)
**File:** `LegacyTaskApp.Data/LegacyTaskApp.Data.csproj`
**Change:** `MongoDB.Driver` `2.11.0` → `2.30.0`
**Reason:** `MongoDB.Driver` 2.19+ supports `net8.0`. Deliberately did **not** jump to the 3.x major: `MongoDbContext` uses the static `BsonClassMap.RegisterClassMap<T>` pattern and `Find(FilterDefinition<T>)`, both of which have breaking API changes in Driver 3.x. Staying on the latest 2.x avoids an unrelated breaking-change migration.

## Entry 5 — Test package bumps
**File:** `LegacyTaskApp.Tests/LegacyTaskApp.Tests.csproj`
**Change:** `xunit` `2.4.1` → `2.9.3`; `xunit.runner.visualstudio` `2.4.3` → `2.8.2`; `Microsoft.EntityFrameworkCore.InMemory` `3.1.*` → `8.0.31`; `Moq` `4.15.2` → `4.20.72`; `Microsoft.NET.Test.Sdk` `16.7.1` → `17.14.1`
**Reason:** `Microsoft.NET.Test.Sdk` 16.x has no .NET 8 test host support (hard requirement to bump). Other test packages bumped to latest stable releases within the same major line (xunit v2) to avoid an unrelated xunit v3 migration.

## Entry 6 — global.json SDK pin
**File:** `global.json`
**Change:** `{"sdk": {"version": "3.1.426", "rollForward": "disable"}}` → `{"sdk": {"version": "8.0.100", "rollForward": "latestFeature"}}`
**Reason:** Repo was hard-pinned to the .NET Core 3.1 SDK with roll-forward disabled, which would block any .NET 8 SDK from being selected. Pinned to `8.0.100` with `rollForward: latestFeature` so the pin still enforces "must be .NET 8" while tolerating whatever 8.0.x feature-band SDK is actually installed (`8.0.425` in this environment).

## Entry 7 — Synchronous middleware → async (real .NET 8 runtime break)
**File:** `LegacyTaskApp.Web/Middleware/RequestLoggingMiddleware.cs`
**Change:** `public void Invoke(HttpContext context)` (calling `_next(context)` synchronously) → `public async Task InvokeAsync(HttpContext context)` (calling `await _next(context)`); also switched `context.Response.Headers.Add(...)` to the `Headers[...]` indexer.
**Reason:** ASP.NET Core's `UseMiddleware<T>()` convention requires the `Invoke`/`InvokeAsync` method to return `Task`; a `void`-returning `Invoke` throws `InvalidOperationException` the first time the middleware pipeline runs. This is a runtime break, not a compile error, so it wasn't caught by `dotnet build` and isn't exercised by `LegacyTaskApp.Tests` (which doesn't reference the Web project) — fixed anyway since it would break `dotnet run`. The header-set change fixes an accompanying ASP0019 analyzer warning newly surfaced by the .NET 8 analyzers (`Headers.Add` throws on a duplicate key; the indexer sets-or-adds).

## Entry 8 — Added classic .sln alongside existing .slnx
**File:** `dotnet3-migration-demo.sln` (new)
**Change:** Generated a standard `.sln` file referencing all four projects.
**Reason:** The repo's only solution file, `dotnet3-migration-demo.slnx`, uses the newer XML-based solution format. The installed .NET 8 SDK (`8.0.425`) cannot parse `.slnx` at the MSBuild level (`MSB4068: The element <Solution> is unrecognized`) and `dotnet build`/`dotnet sln` don't even auto-detect it as a solution file. This is an SDK/tooling gap unrelated to the 3.1→8 code migration; added the classic `.sln` so `dotnet restore`/`build`/`test` work in this environment. The original `.slnx` was left untouched for tooling that does support it.

## Verification
- `dotnet restore dotnet3-migration-demo.sln` — succeeded, 4/4 projects restored.
- `dotnet build dotnet3-migration-demo.sln --no-restore` — **Build succeeded**, 0 errors, 0 non-locale warnings.
- `dotnet test dotnet3-migration-demo.sln --no-build` — **Passed! 94/94 tests, 0 failed, 0 skipped.**

## Not changed (deliberately out of scope)
The repo's `README.md` documents several architecture/code-quality "pitfalls" (God class `TaskManagerService`, `ServiceLocator` static anti-pattern, static `TaskValidator`/`DateHelper` helpers, four-level entity inheritance, hard-coded secrets in `appsettings.json`, `EnableSensitiveDataLogging(true)` unconditional call, `EnsureCreated()` alongside migrations, `IHostBuilder`/`UseStartup<Startup>()` hosting model). None of these are .NET-8 compilation or test breakages — the generic host + `Startup` pattern is still fully supported in .NET 8, and the EF Core APIs used (`HasAlternateKey`, `HasConversion<string>()`, `EnsureCreated()`) are unchanged in EF Core 8. Per the migration skill's Phase 4 guidance ("keep code changes to the absolute minimum required to compile... do not refactor, do not modernize"), these were left as-is; they are code-quality/architecture concerns independent of the runtime migration.
