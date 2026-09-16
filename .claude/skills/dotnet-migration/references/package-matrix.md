# Vendor Core NuGet Packages – Compatibility Matrix

> **Template — fill in from your internal package feed.**
> Source: `<internal-nuget-feed>` (e.g. `https://nuget.internal.example.com/v3/index.json`)
> Generated: `<date>`

Each cell shows the **latest published version** that supports that target framework. `—` means no version exists for that framework.

> ⚠️ **`<VendorSoapCommon>` override:** Use version `<override-version>` — do NOT use this matrix for that package.

| Package | .NET Framework (net4x / netstandard) | .NET Core 3.1 | .NET 8 | Notes |
|---------|--------------------------------------|---------------|--------|-------|
| `<Vendor>.Core.<PackageA>` | — | `<3.x>` | `<8.0.x>` | |
| `<Vendor>.Core.<PackageB>` | `<net48>` | `<3.x>` | `<8.0.x>` | |
| `<Vendor>.Core.<PackageC>` | `<netstandard2.0>` | `<3.x>` | `<8.0.x>` | |
| `<Vendor>.Core.<PackageD>` | — | `<3.x>` | — | Deprecated |
| `<Vendor>.<Microservice>` | — | `<2.x>` | `<8.0.x>` | |

Add one row per internal package; pull the authoritative versions from your package feed.
