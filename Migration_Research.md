# Migration Research — .NET Core 3.1 → .NET 8

## Hosting model
`Program.cs` uses `Host.CreateDefaultBuilder(args).ConfigureWebHostDefaults(...).UseStartup<Startup>()` with a separate `Startup.cs` (`ConfigureServices` / `Configure`). This pattern is **still fully supported in .NET 8** — the generic host + `IStartup` convention was never removed, only de-emphasized in favor of the minimal-hosting template (`WebApplication.CreateBuilder`) introduced in .NET 6. No rewrite is required for the build/runtime to work; kept as-is to minimize change surface, per migration skill guidance.

## System.Configuration.ConfigurationManager / app.config
Not used in this repo — configuration is entirely `appsettings.json` + `IConfiguration`. N/A.

## LangVersion
No `<LangVersion>` set in any `.csproj`. Defaults to the C# version matching the SDK (C# 12 for .NET 8 SDK). No syntax changes required; not opting into new language features since the task is a runtime/package migration, not a code modernization pass.

## ServicePointManager.SecurityProtocol
No usage of `ServicePointManager` or `SecurityProtocolType` anywhere in the codebase (checked via grep). N/A — no obsolete TLS flags to remove.

## Actual breaking changes found in this codebase

1. **`RequestLoggingMiddleware.Invoke(HttpContext)` — synchronous, `void`-returning `Invoke`.**
   ASP.NET Core's convention-based `UseMiddleware<T>()` requires the `Invoke`/`InvokeAsync` method to return `Task`. A `void Invoke(HttpContext)` throws `InvalidOperationException` ("... does not return an object of type 'Task'") the first time the middleware pipeline is built and invoked. This is a **runtime** failure (pipeline construction happens on first request), not a compile error, so it wasn't caught by `dotnet build`. Not exercised by the current test suite (`LegacyTaskApp.Tests` does not reference `LegacyTaskApp.Web`), but it is a genuine correctness bug that would break `dotnet run`, so it's fixed in Phase 4 by converting to `Task InvokeAsync(HttpContext)` and awaiting `_next(context)`.

2. **MongoDB.Driver 2.x → 3.x has breaking API changes** (static `BsonClassMap` registration pattern, `Find(FilterDefinition<T>)` overload resolution) per the repo's own `README.md` pitfall list. Staying on the latest **2.x** release (2.30.0, which fully supports `net8.0`) avoids these breaking changes entirely while still moving to a build that targets .NET 8.

3. **EF Core 3.x → 8 API surface used in `AppDbContext`** (`HasAlternateKey`, `HasConversion<string>()`, `EnsureCreated()` in `TaskRepository`) — verified these APIs are unchanged in EF Core 8 (only semantics/perf notes differ, no signature breaks). No code changes required, only the package version bump.

4. **`Microsoft.NET.Test.Sdk` 16.x does not support the .NET 8 test host** — hard requirement to bump to 17.x, confirmed via nuget.org package listing.

## Package version research
Queried `api.nuget.org/v3-flatcontainer/<id>/index.json` for each package to find the latest stable version:
- EF Core / Identity / NewtonsoftJson MVC integration packages are versioned in lockstep with the ASP.NET Core release train → latest stable `8.0.x` is `8.0.31`.
- `Newtonsoft.Json` versions independently of the TFM → latest stable is `13.0.4`.
- `MongoDB.Driver` versions independently → latest stable overall is `3.11.2`, but 3.x is a breaking major (see above); latest stable **2.x** is `2.30.0`, which lists `net6.0`/`net8.0` compatible assets.
- Test packages (`xunit`, `Moq`, `Microsoft.NET.Test.Sdk`) version independently of target framework; picked latest stable releases that keep the same major line as the original (`xunit` v2, `xunit.runner.visualstudio` v2) to avoid an unrelated xunit v3 migration.

## Feedback loop — new pitfalls found during this migration not in the skill's known-breaks.md
- Synchronous, `void`-returning middleware `Invoke` methods are a runtime (not compile-time) break in ASP.NET Core generally, and can slip through `dotnet build` unnoticed if no integration test exercises the HTTP pipeline. Added as a general lesson: always grep for `public void Invoke(HttpContext` in ASP.NET Core projects during a migration, regardless of target version, since it silently compiles but throws at first request.
