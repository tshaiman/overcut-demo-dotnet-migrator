# Known Breaking Changes — .NET Core 3.1 → .NET 8

These are changes that were discovered and documented during the reference adapter migration (April 2026).
Use this as a checklist — scan the project for each item before building.

---

## Dockerfile Breaking Changes (Alpine runtime image)

### `update-ca-certificates` not found in .NET 8 Alpine runtime image
- **What:** `update-ca-certificates` command is missing in `mcr.microsoft.com/dotnet/aspnet:8.0-alpine`
- **Why broken:** The .NET 8 Alpine image ships leaner than the 3.1 one — `ca-certificates` is no longer pre-installed
- **Error:** `/bin/sh: update-ca-certificates: not found` (exit code 127)
- **Fix:** Install `ca-certificates` via `apk` before calling `update-ca-certificates`, and consolidate the duplicate `apk add ca-certificates` that appears later in the original Dockerfile:

```dockerfile
# Before
RUN update-ca-certificates && \
    addgroup ... && \
    apk add --no-cache icu-libs icu-data-full tzdata aws-cli && \
    ...

# After
RUN apk add --no-cache ca-certificates && \
    update-ca-certificates && \
    addgroup ... && \
    apk add --no-cache icu-libs icu-data-full tzdata aws-cli && \
    ...
```

Also replace the trailing `RUN apk add ca-certificates && apk upgrade` with `RUN apk upgrade --no-cache` — `ca-certificates` is now installed earlier and the duplicate is redundant.

---

## gRPC Breaking Changes

### Grpc.Core → Grpc.Net.Client (Alpine / musl incompatibility)
- **What:** `Grpc.Core` NuGet package ships a glibc-compiled native binary (`libgrpc_csharp_ext.so`)
- **Why broken:** The target runtime image is Alpine (musl libc). glibc binaries cannot run on musl — `libc6-compat` and `gcompat` are insufficient for Grpc.Core's native loader. `dotnet test` throws `System.DllNotFoundException: Unable to load shared library 'libdl.so'`
- **Error:** `DllNotFoundException: Unable to load shared library 'libdl.so' or one of its dependencies`
- **Fix:** Replace `Grpc.Core` with the modern `Grpc.Net.Client` stack, which uses `HttpClient` internally and has no native dependencies:

**In every `.csproj` that references Grpc.Core:**
```xml
<!-- Remove -->
<PackageReference Include="Grpc.Core" Version="*" />
<PackageReference Include="Grpc.Core.Api" Version="*" />

<!-- Add -->
<PackageReference Include="Grpc.Net.Client" Version="2.62.0" />
```

**In code — channel creation:**
```csharp
// Before (Grpc.Core)
using Grpc.Core;
var channel = new Channel("host:port", ChannelCredentials.Insecure);
var channel = new Channel("host:port", new SslCredentials(certContents));

// After (Grpc.Net.Client)
using Grpc.Net.Client;
var channel = GrpcChannel.ForAddress("http://host:port");
var channel = GrpcChannel.ForAddress("https://host:port", new GrpcChannelOptions
{
    HttpHandler = new HttpClientHandler
    {
        ClientCertificates = { cert }  // load from file if needed
    }
});
```

**In code — client construction:**
```csharp
// Before
var client = new MyService.MyServiceClient(channel);

// After — identical, GrpcChannel implements ChannelBase
var client = new MyService.MyServiceClient(channel);
```

**In code — shutdown:**
```csharp
// Before
await channel.ShutdownAsync();

// After
channel.Dispose();  // or await channel.ShutdownAsync() — both work
```

**In Startup.cs / DI registration** (if using `Grpc.AspNetCore`):
```csharp
// Before
services.AddSingleton(new Channel(...));

// After
services.AddGrpcClient<MyService.MyServiceClient>(o => { o.Address = new Uri("http://host:port"); });
// or keep manual channel: services.AddSingleton(GrpcChannel.ForAddress("http://host:port"));
```

- **Notes:**
  - `ChannelCredentials.Insecure` → use `http://` address with `GrpcChannel.ForAddress`
  - `SslCredentials` with PEM string → use `https://` with `HttpClientHandler` + `X509Certificate2`
  - `GrpcChannel` is in `Grpc.Net.Client` namespace; generated stubs (`MyService.MyServiceClient`) are unchanged
  - If the project also references `Google.Protobuf` or `Grpc.Tools`, those are unaffected

---

## Standard .NET Breaking Changes

### DotNetCliToolReference
- **What:** `<DotNetCliToolReference>` element in `.csproj`
- **Why broken:** Removed in .NET 5+. Causes MSBuild errors.
- **Fix:** Delete the entire `<ItemGroup>` block containing it.

### SecurityProtocol obsolete flags
- **What:** `SecurityProtocolType.Tls` and `SecurityProtocolType.Tls11`
- **Why broken:** Marked `[Obsolete]` in .NET 8 → CS0618 compiler warning.
- **Fix:** Remove them. Keep only `SecurityProtocolType.Tls12`. TLS 1.3 is negotiated automatically.

### Assembly.GetEntryAssembly()?.Location
- **What:** Returns empty string when published as single-file app
- **Impact:** Only affects single-file publish (`<PublishSingleFile>true</PublishSingleFile>`)
- **Fix:** Guard against empty string, or use `AppContext.BaseDirectory` instead

---

## Vendor-Specific Package Changes (`<VendorSoapCommon>` v5 → v12)

### Config client namespace moved
- **Old:** `using <VendorConfigClient>;` / assembly: `<VendorConfigClient>`
- **New:** `using <VendorConfigLib>.<VendorConfigClient>;` / assembly: `<VendorConfigLib>`
- **Affects:** `Startup.cs` using directive + `app.config` section type

### app.config section type
- **Old:** `type="<VendorConfigClient>.<ConfigType>, <VendorConfigClient>"`
- **New:** `type="<VendorConfigLib>.<VendorConfigClient>.<ConfigType>, <VendorConfigLib>"`

### ConfigurationManager.ApplicationConfiguration removed
- **Old:** `ConfigurationManager.ApplicationConfiguration.Init();` in Program.cs
- **New:** Removed — `<Vendor>.Core.Middleware` v12 handles this internally via the host builder
- **Fix:** Delete the call

### AdapterConfigOptions namespace moved
- **Old:** resolved from `<Vendor>.Core.Configuration.Repository`
- **New:** `<Vendor>.Core.Configuration.Repository.Options`
- **Fix:** Add `using <Vendor>.Core.Configuration.Repository.Options;`

### Admin client options namespace moved
- **Old:** resolved from `<Vendor>.Core.ClientExtensions.ServiceExtensions`
- **New:** `<Vendor>.Core.ClientExtensions.Models.Options`
- **Fix:** Add `using <Vendor>.Core.ClientExtensions.Models.Options;`

### SOAP middleware registration API renamed
- **Old:** `services.ConfigureSoapAdapaters(config => { config.AddAdapter<IService, Impl>(path); })`
- **New:** `services.ConfigureAdapters(config => { config.AddSoapAdapter<IService, Impl>(path, new BasicHttpBinding()); })`
- **Old:** `app.UseSoapAdapaters();`
- **New:** `app.UseSoapAdapters();`
- **Notes:**
  - Method names had typos ("Adapaters") that were corrected in v12
  - `AddSoapAdapter` now requires an explicit `BasicHttpBinding` argument (`using CoreWCF;`)
  - `AddAdapter<TImpl>(AdapterType)` (1 type arg) is a NEW overload for SSO/Playback adapters — not the same as the old SOAP registration

---

## Test Package Versions (netcoreapp3.1 → net8.0)

| Package | Old | New |
|---------|-----|-----|
| AutoFixture.AutoMoq | 4.11.0 | 4.18.1 |
| AutoFixture.Xunit2 | 4.11.0 | 4.18.1 |
| FluentAssertions | 5.10.3 | 6.12.0 |
| Microsoft.NET.Test.Sdk | 16.6.1 | 17.9.0 |
| Moq | 4.14.1 | 4.20.72 |
| xunit | 2.4.1 | 2.7.0 |
| xunit.runner.visualstudio | 2.4.2 | 2.5.7 |
| coverlet.collector | 1.3.0 | 6.0.2 |

Notes:
- `Microsoft.NET.Test.Sdk` 16.x does not support .NET 8 test host — this is a hard requirement
- `FluentAssertions` 6.x has minor API changes; most v5 assertions compile unchanged
- `Moq` 4.20 removed `Moq.Protected` namespace change — not impactful if not used
