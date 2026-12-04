# ArmsGuard

ArmsGuard is an ASP.NET Core 10 MVC reference and information application for firearm catalog information, licensing guidance, and marketplace enquiries. Catalog administration, user accounts, and marketplace enquiry records are backed by SQL Server; licensing and tracking workflows remain clearly labeled demonstration pages and are not official services or transactions.

## Technologies

- ASP.NET Core MVC and Razor Views targeting .NET 10 (`net10.0`)
- ASP.NET Core Identity with Entity Framework Core and SQL Server (`EnableRetryOnFailure`) for account and role storage
- Dapper with a **Generic Repository** (`DapperRepository<TEntity>`) and **Entity-Specific Repositories** (`WeaponRepository`, `MarketplaceEnquiryRepository`) inheriting from it
- **ASP.NET Core Sessions** (`AddSession` + `IUserSessionService`) for recently viewed weapons, saved reference lists, persisted catalog filters, and admin session diagnostics
- **ASP.NET Core View Components** (6 reusable server-side components across public and admin views, keeping existing Partial Views intact)
- **ASP.NET Core SignalR** (`/hubs/admin-activity` protected by Administrator policy, `/hubs/catalog-updates` for live public catalog refreshes) with local `@microsoft/signalr` client under `wwwroot/lib/microsoft-signalr`
- **ASP.NET Core `IMemoryCache`** (`ICatalogCacheService` / `CatalogCacheService`) caching public weapon catalog data with sliding/absolute expiration and automatic invalidation on Create/Update/Delete
- **Policy-Based & Role-Based Authorization** (`ArmsGuardPolicies` + ASP.NET Core Identity) protecting all AdminLTE endpoints and the admin SignalR hub (`401`/`403` for unauthorized hub requests)
- **xUnit + Moq Unit Testing Project** (`ARMSGUARD.Tests`) testing Generic Repository, Entity-Specific Repositories, `SqlConnectionFactory`, and `CatalogCacheService` in complete isolation without requiring a live SQL Server
- **AdminLTE v4.10.4** + **Bootstrap Icons v1.13.2** (under `wwwroot/lib/adminlte` and `wwwroot/lib/bootstrap-icons`) exclusively for the Administrator section, preserving the existing public-facing ArmsGuard frontend
- Microsoft Azure App Service & Azure SQL deployment readiness (`UseForwardedHeaders`, SQL `DatabaseHealthCheck` at `/health`, WebSockets SignalR config, `appsettings.Production.json`, `ReleaseFolderProfile.pubxml`, and `AZURE_DEPLOYMENT.md`)

## Project Structure

- `Controllers/` — `AccountController`, `AdminController`, `HomeController`, `LicensingController`, `MarketplaceController`, `WeaponController`
- `Data/` — `ApplicationDbContext`, `IdentityRoles`, and `DbInitializer`
- `Models/` — Identity user, weapons, enquiries, session DTOs, and section view models
- `Repositories/Interfaces/` — `IGenericRepository<TEntity>`, `IDapperEntityMap<TEntity>`, `IWeaponRepository`, `IMarketplaceEnquiryRepository`
- `Repositories/Implementations/` — `DapperRepository<TEntity>` base class, Dapper entity maps, and entity-specific `WeaponRepository` and `MarketplaceEnquiryRepository`
- `Services/` — `SessionExtensions`, `IUserSessionService`, and `UserSessionService`
- `ViewComponents/` — `CatalogSummaryViewComponent`, `RecentlyViewedWeaponsViewComponent`, `SessionStatusBadgeViewComponent`, `AdminStatsViewComponent`, `RecentEnquiriesViewComponent`, `AdminNotificationsViewComponent`
- `Views/` — Public Razor views, AdminLTE `Views/Admin/` sections (`Dashboard`, `Weapons`, `Catalog`, `Enquiries`, `Applications`, `Users`, `Settings`), `Views/Shared/Components/*` View Component views, existing Partial Views (`_Navbar`, `_LoginPartial`, `_Footer`, `_ValidationScriptsPartial`), and `_AdminLayout.cshtml`
- `wwwroot/lib/` — `bootstrap` (5.3.3), `adminlte` (4.10.4), `bootstrap-icons` (1.13.2), `jquery`, `jquery-validation`, `jquery-validation-unobtrusive`
- `Properties/PublishProfiles/ReleaseFolderProfile.pubxml` — Secret-free Release publishing profile
- `AZURE_DEPLOYMENT.md` — Step-by-step guide for Microsoft Azure for Students, Azure SQL Database, and Azure App Service

## 50% Milestone Features Implemented

### 1. Generic Repository & Entity-Specific Repositories

- `DapperRepository<TEntity>` implements `IGenericRepository<TEntity>` with parameterized async CRUD (`GetAllAsync`, `GetByIdAsync`, `AddAsync`, `UpdateAsync`, `DeleteAsync`) and exposes `protected` SQL/connection helpers.
- `WeaponRepository : DapperRepository<Weapon>, IWeaponRepository` inherits all generic CRUD operations and adds `SearchAsync`, `GetByNameAsync`, `GetDistinctCategoriesAsync`, `GetDistinctManufacturersAsync`, `GetRecentAsync`, `GetCountAsync`, and `GetCategoryCountsAsync`.
- `MarketplaceEnquiryRepository : DapperRepository<MarketplaceEnquiry>, IMarketplaceEnquiryRepository` inherits all generic CRUD operations and adds `GetByRequesterEmailAsync`, `GetByStatusAsync`, `GetRecentAsync`, `GetCountAsync`, `GetPendingCountAsync`, and `GetStatusCountsAsync`.

### 2. ASP.NET Core Sessions Integration

- Configured in `Program.cs` via `AddDistributedMemoryCache()`, `AddSession(...)` (`ArmsGuard.Session`, HttpOnly, 30-minute idle timeout), and `app.UseSession()`.
- Stores only non-sensitive workflow state via `IUserSessionService` (recently viewed weapons, saved reference list at `/Weapon/Saved`, catalog filter persistence, and admin session action counters).
- ASP.NET Core Identity remains strictly responsible for authentication and role-based authorization; sessions are cleared on logout.

### 3. View Components

Six View Components registered via `@addTagHelper *, ARMSGUARD`:

1. `CatalogSummaryViewComponent` (`<vc:catalog-summary />`) — Live category counts on the Home page.
2. `RecentlyViewedWeaponsViewComponent` (`<vc:recently-viewed-weapons />`) — Session-backed recently viewed strip on Home, Catalog, Details, and Saved pages.
3. `SessionStatusBadgeViewComponent` (`<vc:session-status-badge />`) — Live Saved Reference List counter badge in `_Navbar.cshtml`.
4. `AdminStatsViewComponent` (`<vc:admin-stats />`) — Four AdminLTE small-box KPI cards on `/Admin/Dashboard`.
5. `RecentEnquiriesViewComponent` (`<vc:recent-enquiries />`) — AdminLTE recent enquiries card on `/Admin/Dashboard`.
6. `AdminNotificationsViewComponent` (`<vc:admin-notifications />`) — AdminLTE header bell notification dropdown.

### 4. AdminLTE 4 Admin Dashboard & Sections

Protected by `[Authorize(Roles = IdentityRoles.Administrator)]` and styled exclusively for administrators with **AdminLTE v4.10.4** + **Bootstrap Icons v1.13.2** in `Views/Shared/_AdminLayout.cshtml`:

- `/Admin/Dashboard` — Executive overview with AdminLTE small-boxes, category & enquiry analytics bars, recent enquiries feed, and session summary
- `/Admin/Weapons` — Weapon Management (full CRUD, search/category filter, add form, edit & delete modals)
- `/Admin/Catalog` — Catalog Management (categories taxonomy, manufacturers directory, approved local illustration usage)
- `/Admin/Enquiries` — Marketplace Enquiries management (status filter pills, inline status updates, delete confirmation)
- `/Admin/Applications` (and `/Admin/Licensing`) — Licensing Management demonstration review queue
- `/Admin/Users` — User Management backed by ASP.NET Core Identity (role toggle & lockout management, protecting self-account)
- `/Admin/Settings` — Session diagnostics, architecture overview, and Azure readiness status

### 5. Microsoft Azure Readiness & Deployment Guide

See [AZURE_DEPLOYMENT.md](AZURE_DEPLOYMENT.md) for Azure for Students verification, Azure SQL Database setup, Azure App Service creation, and Visual Studio / CLI deployment instructions.

## Run Locally

1. Ensure .NET 10 SDK and SQL Server LocalDB (or configured `ConnectionStrings__DefaultConnection`) are installed.
2. Optionally set administrator bootstrap environment variables:
   - `BootstrapAdmin__Email`
   - `BootstrapAdmin__Password`
3. Build and run:

```powershell
dotnet restore .\ARMSGUARD.sln
dotnet build .\ARMSGUARD.sln
dotnet run --project .\ARMSGUARD.csproj
```
