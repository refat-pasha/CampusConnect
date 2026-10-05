# Technology Stack & Packages

Versions verified against NuGet on 2026-10-01 for the installed SDK (.NET 10.0.103).
Pinned via **central package management** (`Directory.Packages.props`).

## 1. Runtime

| Component | Version | Why |
|---|---|---|
| .NET SDK | 10.0.103 (pinned in `global.json`) | Installed toolchain; LTS |
| ASP.NET Core | 10.0.3 runtime | MVC + Web API + SignalR in one host |
| C# | 14 | Collection expressions, primary constructors, `field` keyword |
| SQL Server | 2019+ / Express | Required target DB |
| Bootstrap | 5.3.x | Layout, components, responsive utilities |
| jQuery | 3.7.x | Bootstrap JS dependency |
| Chart.js | 4.x | Dashboard charts, no server-side rendering |

## 2. NuGet packages by project

### CampusConnect.Infrastructure
| Package | Version | Purpose |
|---|---|---|
| `Microsoft.EntityFrameworkCore.SqlServer` | 10.0.12 | EF Core provider |
| `Microsoft.EntityFrameworkCore.Design` | 10.0.12 | Migrations, design-time factory |
| `Microsoft.AspNetCore.Identity.EntityFrameworkCore` | 10.0.12 | Identity + EF stores |
| `Serilog.AspNetCore` | 10.0.0 | Structured logging |
| `Serilog.Sinks.Console` | 6.1.1 | Dev console sink |
| `Serilog.Sinks.File` | 7.0.0 | Rolling file sink |
| `Serilog.Sinks.MSSqlServer` | 10.0.0 | SQL audit sink |
| `Hangfire.AspNetCore` | 1.8.25 | Background jobs |
| `Hangfire.SqlServer` | 1.8.25 | Job storage |
| `QuestPDF` | 2026.9.1 | Transcript, receipt, report PDF |

### CampusConnect.Application
| Package | Version | Purpose |
|---|---|---|
| `FluentValidation` | 12.1.1 | Request validation |
| `FluentValidation.DependencyInjectionExtensions` | 12.1.1 | DI registration |
| `Mapster` | 10.0.13 | Object-to-DTO mapping (see licensing note) |
| `Mapster.DependencyInjection` | 10.0.13 | DI registration for `IMapper` |
| `Microsoft.Extensions.Caching.Abstractions` | 10.0.x | `ICacheService` abstraction |
| `Microsoft.Extensions.Options.ConfigurationExtensions` | 10.0.x | Typed options binding |

### CampusConnect.Web
| Package | Version | Purpose |
|---|---|---|
| `Microsoft.AspNetCore.Authentication.JwtBearer` | 10.0.12 | API auth |
| `Swashbuckle.AspNetCore` | 10.2.3 | OpenAPI/Swagger |
| `Microsoft.AspNetCore.RateLimiting` | built-in | Auth endpoint throttling |

### CampusConnect.Tests
| Package | Version | Purpose |
|---|---|---|
| `xunit` | 2.9.3 | Test framework |
| `xunit.runner.visualstudio` | 3.x | VSTest adapter |
| `Microsoft.NET.Test.Sdk` | 18.x | Test host |
| `Moq` | 4.21.0 | Mocking |
| `FluentAssertions` | **7.2.2** | Assertions (see licensing) |
| `Microsoft.AspNetCore.Mvc.Testing` | 10.0.12 | `WebApplicationFactory` |
| `Microsoft.EntityFrameworkCore.InMemory` | 10.0.12 | Fast unit-test provider |
| `coverlet.collector` | 6.x | Coverage |

### Licensing decisions (important for a public portfolio repo)

| Package | Issue | Decision |
|---|---|---|
| ~~AutoMapper~~ **replaced by Mapster 10.0.13** | v15+ requires a paid commercial license. v14 is MIT but is affected by **CVE-2026-32933** (CVSS 7.5, DoS via uncontrolled recursion) and is EOL with no patch — so no MIT, non-vulnerable AutoMapper version exists. | Use **Mapster** (MIT, actively maintained, no known advisories, ~4× faster). `Directory.Packages.props` carries the reasoning. |
| `FluentAssertions` | v8+ moved to a commercial license | Pin **7.2.2**, the last Apache-2.0 release. |
| ~~System.Linq.Dynamic.Core~~ **removed** | Feeding a client-supplied column name into a runtime expression parser is an injection risk and is parsed on every request. | Repository ordering takes an explicitly **whitelisted lambda** instead. One fewer dependency, compiled sorting, and tampering with `sortBy` cannot alter generated SQL. |
| `QuestPDF` | Community license is free for individuals and small organizations | Acceptable for a portfolio project; swap for a client call if commercialized. Documented in README. |
| Everything else | Permissive OSS | No action. |

A repo can only honestly be MIT-licensed if its dependencies allow it — these pins
make that true.

## 3. Front-end libraries

Bootstrap 5.3, jQuery 3.7, Bootstrap Icons 1.11 — vendored under `wwwroot/lib/` so a fresh
clone renders identically.

Chart.js 4.4.7 is vendored the same way (`wwwroot/lib/chart.js/`), added in Phase 12 for the
dashboard. There is **no `libman.json`** — the libraries are committed directly, so an earlier
version of this document claiming they were "pinned in libman.json" was wrong. When adding a
front-end library, download it into `wwwroot/lib/<name>/` and commit its licence alongside it;
do not reference a CDN, so the app keeps working offline and in an air-gapped deployment.

## 4. Deliberate exclusions

| Not used | Why |
|---|---|
| **Redis** | No second datastore without a measured need. `ICacheService` is abstracted, so adding Redis later touches one implementation. Claiming Redis that isn't running is a red flag in an interview. |
| **MediatR** | Message dispatch in a single-process app is ceremony. Validation uses a small action filter instead. |
| **Blazor / React / Angular SPA** | Razor + Bootstrap satisfies "responsive, modern, not the default template" with far less machinery, and the API already enables a future SPA. |
| **Dapper** | EF Core with projections covers the read paths; a second data-access style dilutes the story. |
| **Kubernetes / Helm** | Overkill for a single ERP; Docker + Azure App Service is the realistic path. |
| **`dynamic` / `ExpandoObject`** | Explicit DTOs only. |
| **`EnsureCreated()`** | Migrations are checked in instead. |
| **Auto-generated SQL scripts in source** | Only the generated idempotent script is committed, for deployment. |

## 5. Central package management

`Directory.Packages.props` defines one version per package; projects reference
versions **without** numbers, preventing version drift across projects.

```xml
<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
    <CentralPackageTransitivePinningEnabled>true</CentralPackageTransitivePinningEnabled>
  </PropertyGroup>
  <ItemGroup>
    <PackageVersion Include="Microsoft.EntityFrameworkCore.SqlServer" Version="10.0.12" />
    <PackageVersion Include="Mapster" Version="10.0.13" />
    <PackageVersion Include="FluentAssertions" Version="7.2.2" />
  </ItemGroup>
</Project>
```

## 6. Configuration and secrets

| Setting | Source |
|---|---|
| Connection string | `appsettings.Development.json` locally; **User Secrets** / env var `ConnectionStrings__Default` |
| JWT signing key | env var `Jwt__SigningKey` — length-validated at startup, never in git |
| Serilog connection | env var `Serilog__ConnectionString` |
| Demo seed passwords | `appsettings.Development.json` (`SeedOptions`), never in production |
| File upload root | `StorageOptions:RootPath` → `storage/` (git-ignored) |

Startup **fails fast** when a required production secret is missing or too short,
instead of silently falling back to a default.