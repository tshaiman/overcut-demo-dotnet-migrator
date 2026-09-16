# Migration Research — netcoreapp3.1 → net8.0

## Hosting model
`Program.cs` + `Startup.cs` using `Host.CreateDefaultBuilder().ConfigureWebHostDefaults(...).UseStartup<Startup>()` remains fully supported in .NET 8 (the generic-host `IHostBuilder` pattern was never removed, it's just no longer the default template). **No rewrite to the minimal-hosting `WebApplication.CreateBuilder()` API is required.**

## Newtonsoft.Json
`AddControllersWithViews().AddNewtonsoftJson()` continues to work in .NET 8 via `Microsoft.AspNetCore.Mvc.NewtonsoftJson`, as long as the package version matches the target TFM (8.0.x). `[JsonProperty]`/`[JsonIgnore]`/`[JsonConverter]` on `TaskSummaryModel` are honored because this app keeps Newtonsoft as the *global* formatter — no dual-serializer issue here since STJ is never invoked for MVC responses. `TaskApiController.GetSummary()` calls `JsonConvert.SerializeObject` directly, which is unaffected either way.

## Synchronous middleware
`RequestLoggingMiddleware.Invoke(HttpContext)` returns `void`. Convention-based middleware registered via `app.UseMiddleware<T>()` requires the `Invoke`/`InvokeAsync` method to return `Task` — the middleware factory throws `InvalidOperationException` at first request if it doesn't. This must become `Task InvokeAsync(HttpContext context)` with `await _next(context)`. `AllowSynchronousIO` (default `false` since 3.0) is a separate, secondary concern for synchronous *stream* reads/writes — not triggered here, but the `Task`-return requirement is a hard blocker regardless of target framework version.

## EF Core 3.1 → 8
- `HasAlternateKey` — unique-constraint semantics unchanged through EF 8; no migration needed.
- `Property(...).HasConversion<string>()` — the generic `HasConversion<TProvider>()` shorthand for enum↔string is still present in EF 8 (`EnumToStringConverter<T>` is what it produces under the hood); no code change required.
- `EnsureCreated()` (in `TaskRepository`, currently unused/unregistered in DI) still behaves the same — does not apply pending migrations. Left as-is since it's dead code not wired into `Startup`.
- `EnableSensitiveDataLogging(true)` unconditionally — unrelated to the framework upgrade (a pre-existing security smell), left untouched per "minimum changes to compile" guidance.

## MongoDB.Driver
2.x builds already multi-target `netstandard2.1`, so they run fine on .NET 8 as long as the version is recent enough to be maintained/pushed to nuget with net8-compatible dependencies. The breaking API changes (`BsonClassMap` static registration deprecation, `Find(FilterDefinition<T>)` overload changes) only land in **MongoDB.Driver 3.x** — staying on the latest 2.x line avoids all of that and requires zero code changes.

## Test packages
`Microsoft.NET.Test.Sdk` 16.x does not support the .NET 8 test host — hard requirement to bump to 17.x. `xunit`/`xunit.runner.visualstudio`/`Moq`/`Microsoft.EntityFrameworkCore.InMemory` all need matching major bumps for .NET 8; most APIs used in the existing tests (`[Fact]`, `[Theory]`, `[MemberData]`, `Assert.*`) are unchanged across these version bumps.

## global.json
Pinned to `3.1.426` with `rollForward: disable` — must be updated to a `net8.0` SDK version or the CLI refuses to resolve any SDK at all (confirmed: `dotnet` commands fail with "Requested SDK version: 3.1.426 ... not found" while only 8.0.425 is installed).

## TLS / ServicePointManager
Not used anywhere in this codebase — N/A.
