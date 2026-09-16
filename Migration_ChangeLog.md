# Migration Changelog — netcoreapp3.1 → net8.0

## Entry 1 — global.json SDK pin
**File:** `global.json`
**Change:** `"version": "3.1.426", "rollForward": "disable"` → `"version": "8.0.100", "rollForward": "latestMinor"`
**Reason:** Only the .NET 8 SDK is installed in this environment; the strict 3.1 pin made every `dotnet` command fail SDK resolution. `latestMinor` lets it resolve to whatever 8.0.x patch is present (8.0.425) instead of requiring an exact match.

## Entry 2 — TargetFramework in all four `.csproj`
**Files:** `LegacyTaskApp.Domain/LegacyTaskApp.Domain.csproj`, `LegacyTaskApp.Data/LegacyTaskApp.Data.csproj`, `LegacyTaskApp.Web/LegacyTaskApp.Web.csproj`, `LegacyTaskApp.Tests/LegacyTaskApp.Tests.csproj`
**Change:** `<TargetFramework>netcoreapp3.1</TargetFramework>` → `<TargetFramework>net8.0</TargetFramework>`
**Reason:** Direct one-step TFM upgrade; no intermediate .NET 5/6/7 stop needed.

## Entry 3 — NuGet package upgrades
**File:** `LegacyTaskApp.Web/LegacyTaskApp.Web.csproj`
**Change:** `Microsoft.AspNetCore.Mvc.NewtonsoftJson` 3.1.* → 8.0.11, `Newtonsoft.Json` 13.0.1 → 13.0.3, `Microsoft.AspNetCore.Identity.UI` 3.1.* → 8.0.11
**Reason:** 3.1.* package builds target `netcoreapp3.1` and cannot load under a net8.0 app; matching 8.0.x builds are required.

**File:** `LegacyTaskApp.Data/LegacyTaskApp.Data.csproj`
**Change:** `Microsoft.EntityFrameworkCore`, `.SqlServer`, `.Tools` 3.1.* → 8.0.11; `MongoDB.Driver` 2.11.0 → 2.28.0
**Reason:** EF Core 8.0.x is required for net8.0. Stayed on the latest **2.x** MongoDB.Driver line deliberately — `BsonClassMap` static registration and the `Find(FilterDefinition<T>)` builder syntax used in `MongoDbContext` are only deprecated/changed in Driver **3.x**; the 2.x line runs on net8.0 with zero code changes.

**File:** `LegacyTaskApp.Domain/LegacyTaskApp.Domain.csproj`
**Change:** `Newtonsoft.Json` 13.0.1 → 13.0.3, `Microsoft.AspNetCore.Identity.EntityFrameworkCore` 3.1.* → 8.0.11
**Reason:** Same TFM-matching requirement as above.

**File:** `LegacyTaskApp.Tests/LegacyTaskApp.Tests.csproj`
**Change:** `xunit` 2.4.1 → 2.9.2, `xunit.runner.visualstudio` 2.4.3 → 2.8.2, `Microsoft.EntityFrameworkCore.InMemory` 3.1.* → 8.0.11, `Moq` 4.15.2 → 4.20.72, `Microsoft.NET.Test.Sdk` 16.7.1 → 17.11.1
**Reason:** `Microsoft.NET.Test.Sdk` 16.x cannot host the net8.0 test runner at all (hard requirement to bump). The rest are matching major-version bumps for net8.0 compatibility; no test source code required changes — `[Fact]`/`[Theory]`/`[MemberData]`/`Assert.*` usage is unchanged across these versions.

## Entry 4 — RequestLoggingMiddleware: void Invoke → async InvokeAsync
**File:** `LegacyTaskApp.Web/Middleware/RequestLoggingMiddleware.cs`
**Change:** `public void Invoke(HttpContext context) { ...; _next(context); }` → `public async Task InvokeAsync(HttpContext context) { ...; await _next(context); }`
**Reason:** Convention-based middleware registered via `app.UseMiddleware<T>()` requires the `Invoke`/`InvokeAsync` method to return `Task`; the middleware factory throws `InvalidOperationException` on the first request otherwise. Calling `_next(context)` without awaiting it also meant downstream exceptions and completion weren't observed by this middleware. Left `UserContextMiddleware` untouched — it already uses the correct `Task InvokeAsync(HttpContext)` pattern.

## Entry 5 — Solution file: .slnx → .sln
**Files:** removed `dotnet3-migration-demo.slnx`, added `dotnet3-migration-demo.sln`
**Change:** Same four projects, new format.
**Reason:** The installed .NET 8 SDK (8.0.425) does not recognize the `.slnx` XML solution format for `dotnet build`/`dotnet test`/`dotnet restore` (`MSB4068`/`MSB1003`) and there is no other SDK on this machine to fall back to. A classic `.sln` restores solution-level `dotnet build`/`dotnet test` exactly as documented in `README.md`.

## Not changed (intentionally out of scope)

These items are called out by name in `README.md`'s "Known Pitfalls" section as intentionally-embedded design smells, but none of them are .NET-8 compile or runtime blockers, and the migration skill's guidance is to make the *minimum* change needed to compile/run on .NET 8 — not to refactor:

- `TaskManagerService` God class, `ServiceLocator` static resolution, static `TaskValidator`/`DateHelper` helpers, deep `TaskItem` inheritance chain — architectural smells, unaffected by the TFM change.
- `AppDbContext.OnConfiguring` unconditional `EnableSensitiveDataLogging(true)` — pre-existing security smell, not framework-version-related.
- `HasAlternateKey(t => t.Slug)` and `.HasConversion<string>()` on `TaskItem.Priority` — both APIs are unchanged in EF Core 8; no migration action needed.
- `TaskRepository.EnsureCreated()` — unused/unregistered in DI, dead code; behavior unchanged in EF Core 8 regardless.
- Hard-coded connection strings/secrets in `appsettings.json` and `AppDbContextFactory` — pre-existing secrets-management smell, unrelated to the runtime upgrade.
- `TaskApiController` binding-attribute/`ActionResult<T>`/manual `ModelState.IsValid` patterns — all still compile and behave the same under `[ApiController]` in .NET 8; changing them would be an API-surface redesign, not a migration requirement.
