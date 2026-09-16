# LegacyTaskApp — .NET 3.1 Migration Demo

A deliberately crafted legacy .NET 3.1 multi-project solution that serves as a test harness for AI-driven migration agents upgrading .NET 3.1 applications to .NET 8.

---

## Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/8.0) (pinned via `global.json`)
- [Docker](https://docs.docker.com/get-docker/)
- [Docker Compose](https://docs.docker.com/compose/install/)

---

## Getting Started

**1. Start the databases**

```bash
docker compose up -d
```

**2. Restore NuGet packages**

```bash
dotnet restore
```

**3. Build the solution**

```bash
dotnet build
```

**4. Run the web application**

```bash
dotnet run --project LegacyTaskApp.Web
```

The app will be available at `https://localhost:5001` (or `http://localhost:5000`).

---

## Known Pitfalls

The following patterns are **intentionally embedded** in this codebase. Each one will break or require manual intervention during a .NET 3.1 → .NET 8 upgrade.

1. **Startup.cs (IHostBuilder pattern)** — `Program.cs` uses `Host.CreateDefaultBuilder` and `UseStartup<Startup>()`, a hosting model removed in .NET 6+ in favour of the minimal hosting API.

2. **Newtonsoft.Json (global formatter)** — `AddNewtonsoftJson()` replaces the default `System.Text.Json` formatter globally, so migrating to .NET 8 requires explicitly keeping the package or migrating all `[JsonProperty]`/`[JsonIgnore]` attributes to their STJ equivalents.

3. **Synchronous middleware (AllowSynchronousIO)** — `RequestLoggingMiddleware` uses a synchronous `Invoke(HttpContext)` signature, which throws at runtime in .NET 8 because `AllowSynchronousIO` defaults to `false`.

4. **EF Core 3.x patterns** — `AppDbContext` uses `HasAlternateKey`, `HasConversion<string>()` for enums, and `EnsureCreated()` in the repository constructor — all patterns that changed behaviour or were superseded in EF Core 5+.

5. **MongoDB.Driver 2.x** — `MongoDbContext` uses the static `BsonClassMap.RegisterClassMap<T>` registration pattern and the `Find(FilterDefinition<T>)` builder syntax, both of which have breaking changes in MongoDB.Driver 3.x.

6. **God class (TaskManagerService)** — `TaskManagerService` violates the Single Responsibility Principle by bundling task CRUD, user management, validation, notification formatting, and CSV export into a single 16-method class.

7. **Service Locator** — The static `ServiceLocator` class holds a reference to `IServiceProvider` and is called directly in `TasksController.ExportCsv`, bypassing the DI container entirely.

8. **Static helpers (TaskValidator / DateHelper)** — Business logic lives in static classes that cannot be injected, substituted, or mocked, making the code hard to test and inflexible.

9. **Deep inheritance** — `TaskItem` sits at the bottom of a four-level chain (`BaseEntity` → `AuditableEntity` → `NamedEntity` → `TaskItem`), creating fragile base-class coupling where composition would be more appropriate.

10. **Hard-coded secrets** — SQL Server and MongoDB connection strings, including the SA password, are stored as plain literals in `appsettings.json` with no environment variable overrides or secrets management.

---

## Running Tests

```bash
dotnet test
```

All tests target .NET 8 and use xUnit with the EF Core InMemory provider. Zero failures are expected on a clean .NET 8 SDK installation.
