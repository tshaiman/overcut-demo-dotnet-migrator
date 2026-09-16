---
name: dotnet-migration
description: >
  Use this skill when the user wants to migrate a .NET Core 3.1 (or earlier) project to .NET 8 (or any modern .NET version).
  Triggers on phrases like "migrate to .NET 8", "upgrade from netcoreapp3.1", "upgrade to net8.0", ".NET 8 migration",
  "upgrade our adapters to .NET 8", "convert .csproj to .NET 8", or when the user is working on a vendor
  adapter project and mentions upgrading, migrating, or modernizing the runtime.
  This skill covers the full process: planning, execution, known breaking changes, build-failure diagnosis, and changelog.
  Use it even if the user only asks "what do I need to change?" — the skill guides the whole workflow, not just the mechanical edits.
---

# .NET Core 3.1 → .NET 8 Migration Skill

## Overview

Migrating from `netcoreapp3.1` to `net8.0` is a **direct one-step upgrade** — no need to step through .NET 5, 6, or 7.
The work is mostly mechanical: update TFMs, update packages, fix the small set of breaking changes that surface.

For vendor adapter projects specifically, this skill also embeds the known package API changes discovered during the first real migration (a reference adapter migration, April 2026). Read `references/known-breaks.md` for the full catalogue.

---

## Success Criteria

You are not done until **all** of the following are true:

- [ ] `dotnet build` exits with code 0 (zero errors, zero unresolved packages)
- [ ] `dotnet test` exits with code 0 (all tests pass)
- [ ] `Migration_Plan.md` exists in repo root with every item checked off ✅
- [ ] `Migration_ChangeLog.md` exists in repo root with an entry for every change made
- [ ] Every change is committed with a meaningful commit message (conventional commits, one commit per phase minimum)
- [ ] All commits are pushed to the feature branch

> The pull request is created by the orchestrator after you finish — do not run `gh pr create` yourself.

---

## Phase 0: Preparation

Before touching any files:

1. **Confirm you are on a feature branch**, not `master`/`main`.
2. **Read all `.csproj` files** in the solution to inventory:
   - Current `<TargetFramework>` values
   - All `<PackageReference>` items (name + version)
   - Any `<DotNetCliToolReference>` items (must be removed)
3. **Check for Docker/CI** — scan repo root for `Dockerfile`, `docker-compose*.yml`, `.github/workflows/`, `azure-pipelines.yml`, `Jenkinsfile`. Note what needs updating.
4. **Load the package compatibility matrix** — always read `references/package-matrix.md` bundled with this skill. This is the authoritative source for internal package versions.
5. **Write a migration plan** — document what you found in steps 1–4 as a `Migration_Plan.md` in the repo root. Use a simple numbered checklist. **Proceed immediately to Phase 1** — do not wait for user input.

---

## Phase 1: Research

Even if the project looks simple, do a quick research pass before editing anything.

- Confirm whether `Startup.cs` + `Program.cs` pattern is in use (still supported in .NET 8 — no rewrite needed)
- Check if `System.Configuration.ConfigurationManager` / `app.config` is used (supported in .NET 8 via NuGet package, usually pulled transitively)
- Check for `<LangVersion>` — `latest` resolves to C# 12 in .NET 8; no syntax changes needed unless you want new features
- Check `ServicePointManager.SecurityProtocol` — `Tls` (1.0) and `Tls11` are obsolete in .NET 8 and cause CS0618 warnings

Save research findings to `Migration_Research.md`.

**After this phase:** `git add -A && git commit -m "docs(migration): Phase 0-1 — plan and research"`

---

## Phase 2: Project File Changes

### 2.1 Target Framework

In every `.csproj`:
```xml
<!-- Before -->
<TargetFramework>netcoreapp3.1</TargetFramework>

<!-- After -->
<TargetFramework>net8.0</TargetFramework>
```

### 2.2 Remove DotNetCliToolReference

The `DotNetCliToolReference` element is obsolete since .NET 5 and causes MSBuild errors in .NET 8. Remove the entire `<ItemGroup>` that contains it:
```xml
<!-- Remove this entire block -->
<ItemGroup>
  <DotNetCliToolReference Include="Microsoft.VisualStudio.Web.CodeGeneration.Tools" Version="..." />
</ItemGroup>
```

### 2.3 NuGet Packages

**Internal packages (`<Vendor>.Core.*`, `<VendorSoapCommon>`):**
- These ship TFM-specific builds. The `3.x` versions target `netcoreapp3.1`; you must use the `8.0.x` builds.
- For the target versions, always use `references/package-matrix.md` bundled with this skill.
- ⚠️ `<VendorSoapCommon>` has a special override version: **`<override-version>`** — do not use the matrix for this package.

**Test packages:** All common test packages require major bumps for .NET 8. See `references/known-breaks.md` → Test Packages section for the mapping.

**After this phase:** `git add -A && git commit -m "chore(phase-2): update TFM and NuGet packages to .NET 8"`

---

## Phase 3: Config File Changes

### app.config — vendor config section

If the project uses the vendor config section, replace the section type declaration:
```xml
<!-- Before -->
<section name="<ConfigSection>" type="<VendorConfigClient>.<ConfigType>, <VendorConfigClient>" allowLocation="true" allowDefinition="Everywhere"/>

<!-- After -->
<section name="<ConfigSection>" type="<VendorConfigLib>.<VendorConfigClient>.<ConfigType>, <VendorConfigLib>" allowLocation="true" allowDefinition="Everywhere"/>
```
This is because the config client was extracted from `<VendorSoapCommon>` into a standalone `<VendorConfigLib>` package in v12.

**After this phase:** `git add -A && git commit -m "chore(phase-3): update app.config section types"`

---

## Phase 4: Code Changes

Keep code changes to the **absolute minimum required to compile**. Do not change C# language syntax, do not refactor, do not modernize — only fix what the compiler errors demand.

### TLS Protocols (Program.cs)

Remove the obsolete flags:
```csharp
// Before
ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;

// After
ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
```
.NET 8 negotiates TLS 1.3 automatically; `Tls12` is the safe minimum to keep for backward compatibility.

### Startup.cs — using directives

When `<VendorSoapCommon>` is upgraded to v12, several types move to new namespaces. Update `using` directives as needed:

| Old | New |
|-----|-----|
| `using <VendorConfigClient>;` | `using <VendorConfigLib>.<VendorConfigClient>;` |
| _(add)_ | `using CoreWCF;` |
| _(add)_ | `using <Vendor>.Core.Configuration.Repository.Options;` |
| _(add)_ | `using <Vendor>.Core.ClientExtensions.Models.Options;` |

### Startup.cs — SOAP adapter registration (`<VendorSoapCommon>` v12 API change)

The SOAP middleware registration API changed in v12:

```csharp
// Before
services.ConfigureSoapAdapaters(config =>
{
    config.AddAdapter<IService, Service>("/Service.svc");
    config.AddAdapter<IMonitor<AdapterConfig>, Monitor>("/Monitor.svc");
});
// ...
app.UseSoapAdapaters();

// After
services.ConfigureAdapters(config =>
{
    config.AddSoapAdapter<IService, Service>("/Service.svc", new BasicHttpBinding());
    config.AddSoapAdapter<IMonitor<AdapterConfig>, Monitor>("/Monitor.svc", new BasicHttpBinding());
});
// ...
app.UseSoapAdapters();
```

Key differences:
- `ConfigureSoapAdapaters` (typo) → `ConfigureAdapters`
- `AddAdapter<TService, TImpl>(path)` → `AddSoapAdapter<TService, TImpl>(path, new BasicHttpBinding())`
- `UseSoapAdapaters` (typo) → `UseSoapAdapters`
- The new `AddAdapter<TImpl>(AdapterType)` overload (1 type arg) is for SSO/Playback adapters — do not confuse it with SOAP registration

### Program.cs — ApplicationConfiguration.Init()

If the code calls `ConfigurationManager.ApplicationConfiguration.Init()`, remove it entirely:
```csharp
// Remove this line — <Vendor>.Core.Middleware v12 handles init internally
ConfigurationManager.ApplicationConfiguration.Init();
```
`ApplicationConfiguration` was removed from `<Vendor>.Core.Middleware` in v12. The host builder (`<VendorWebHostBuilder>.RunWebServerAsync<Startup>()`) now handles this automatically.

**After this phase:** `git add -A && git commit -m "chore(phase-4): apply minimum code changes for .NET 8 compilation"`

---

## Phase 5: Build & Fix

```bash
dotnet restore <solution>.sln
dotnet build <solution>.sln --no-restore
```

If build fails, diagnose using the pattern in the next section before making any changes.

**After a clean build:** `git add -A && git commit -m "chore(phase-5): fix build — dotnet build passes"`

---

## Phase 6: Diagnosing Unexpected Compile Errors

When a type or method is not found after a package upgrade, the cause is almost always a **namespace or method rename** in the new package version. The strategy:

### Step 1: Identify which package owns the missing symbol

Look at the error: `CS0246: The type 'Foo' could not be found`. Check which `using` statement it came from.

### Step 2: Inspect the new package's DLL with `strings`

```bash
# Find the DLL in the NuGet cache
find ~/.nuget/packages/<package-name-lowercase> -name "*.dll" | grep "net8"

# Search for the new namespace
strings <path-to.dll> | grep -E "^[A-Z][a-zA-Z\.]+" | sort -u | head -40

# Search for a specific type or method name
strings <path-to.dll> | grep -i "TypeName\|MethodName" | sort -u
```

This works because .NET DLLs contain namespace and type name strings that `strings` can extract.

### Step 3: Add the correct using directive or update the call

Once you know the new namespace, update the `using` directive. If the method signature changed, check the new signature using the same `strings` technique or by writing a tiny reflection program.

### Step 4: If `strings` isn't enough — minimal reflection program

```bash
mkdir -p /tmp/reflector && cat > /tmp/reflector/reflector.csproj << 'EOF'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework></PropertyGroup>
</Project>
EOF
cat > /tmp/reflector/Program.cs << 'CSEOF'
using System;
using System.Reflection;
var asm = Assembly.LoadFrom("<path-to.dll>");
foreach (var t in asm.GetTypes())
    Console.WriteLine(t.FullName + " | " + string.Join(", ", Array.ConvertAll(t.GetMethods(BindingFlags.Public|BindingFlags.Instance|BindingFlags.DeclaredOnly), m => m.ToString())));
CSEOF
dotnet run --project /tmp/reflector
```

---

## Phase 7: Test & Verify

```bash
dotnet test <solution>.sln --no-build
```

All tests must pass. If tests fail due to updated test package APIs (e.g., FluentAssertions 6.x changed some assertion syntax), fix only the test infrastructure — do not change application logic.

**After all tests pass:** `git add -A && git commit -m "chore(phase-7): all tests pass on .NET 8"`

---

## Phase 8: Documentation

After a successful build + test:

1. Update the task tracker in `Migration_Plan.md` (mark all ✅)
2. Append entries to `Migration_ChangeLog.md` for every change made, following this format:

```markdown
## Entry N — [Short Title]
**File:** `path/to/file`
**Change:** what was changed (before → after)
**Reason:** why this was necessary
```

**After this phase:** `git add -A && git commit -m "docs(phase-8): complete Migration_Plan and Migration_ChangeLog"`

---

## Phase 9: CI/CD — Dockerfile and Jenkinsfile (shared adapters repo)

The `Dockerfile` and `Jenkinsfile` live in the shared **`<adapters-repo>`** repo, not in the individual adapter repos. Changes here affect all adapters, so they must be branch-gated.

Document the required changes in `Migration_Plan.md` under a "CI/CD Notes" section if those files are not present in this repository.

### 9.1 Dockerfile.net8

Create `Dockerfile.net8` alongside the existing `Dockerfile` in the `<adapters-repo>` repo root. Key differences from the 3.1 original:

| Item | Old (`Dockerfile`) | New (`Dockerfile.net8`) |
|------|--------------------|------------------------|
| SDK image | `mcr.microsoft.com/dotnet/core/sdk:3.1-alpine` | `mcr.microsoft.com/dotnet/sdk:8.0-alpine` |
| Runtime image | `mcr.microsoft.com/dotnet/core/aspnet:3.1-alpine` | `mcr.microsoft.com/dotnet/aspnet:8.0-alpine` |
| Diagnostic tool versions | `6.0.351802` | `8.0.547301` |
| `ENV` syntax | `ENV VAR value` (deprecated) | `ENV VAR=value` |

> ⚠️ The `/core/` segment in the image path was removed starting .NET 5. Using `dotnet/core/sdk:8.0` will fail with a pull error.

### 9.2 Jenkinsfile — branch-gated Dockerfile selection

In `buildDockerAndPushToEcr()`, add a ternary before the `docker build` call to select the correct Dockerfile based on branch name:

```groovy
def DOCKERFILE = BRANCH_NAME_LC.contains("feature/net8") ? "Dockerfile.net8" : "Dockerfile"
```

### 9.3 Jenkinsfile — branch-gated SDK image for tests

```groovy
def DOTNET_SDK_IMAGE = BRANCH_NAME_LC.contains("feature/net8") ? "mcr.microsoft.com/dotnet/sdk:8.0" : "mcr.microsoft.com/dotnet/sdk:3.1"
```

---

## Reference Files

- `references/known-breaks.md` — Full catalogue of known breaking changes: standard .NET ones + vendor-specific package API changes discovered in the reference adapter migration
- `references/package-matrix.md` — Internal vendor package compatibility matrix (fallback when `<packages-manifest>` is not in the target repo)

Read these before starting if you want the full context; the main sections above summarize the most common cases.
