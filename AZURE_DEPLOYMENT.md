# Deploying ArmsGuard to Microsoft Azure App Service

This guide documents Microsoft Azure App Service compatibility for **ArmsGuard (.NET 10 MVC)**, how to create and verify a **Microsoft Azure for Students** account yourself, how to configure **Azure SQL Database** and **Azure App Service**, and how to publish and verify your deployment.

> **Security notice:** Never share, commit, or expose your Microsoft account password, SQL passwords, or `BootstrapAdmin__Password` in source control. Configure all secrets strictly inside Azure Portal **Environment variables** or local User Secrets.

---

## 1. Azure App Service Compatibility Review

ArmsGuard has been reviewed and prepared in `Program.cs` and `appsettings.Production.json` for Microsoft Azure App Service (both **Linux** and **Windows** App Service plans):

| Area | Configuration in ArmsGuard | Why It Matters on Azure |
| --- | --- | --- |
| Target Framework | `.NET 10` (`net10.0`) | Supported directly on Azure App Service `.NET 10` runtime stack |
| Reverse Proxy / HTTPS | `UseForwardedHeaders()` (`X-Forwarded-For`, `X-Forwarded-Proto`) | Azure App Service terminates TLS at its front-end load balancer |
| Secure Cookies | `CookieSecurePolicy.Always` in `Production` for `ArmsGuard.Identity` & `ArmsGuard.Session` | Prevents cookie downgrade over HTTPS on `*.azurewebsites.net` |
| SQL Transient Resilience | EF Core `EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: 10s)` | Recovers automatically from Azure SQL transient errors and serverless auto-pause wakeups |
| Health Probe | `MapHealthChecks("/health")` with `DatabaseHealthCheck` (`SELECT 1`) | Verifies both app liveness and live Azure SQL connectivity |
| SignalR Real-Time Hubs | `/hubs/admin-activity` (Administrator policy) & `/hubs/catalog-updates` (`KeepAlive: 15s`, `ClientTimeout: 30s`) | Compatible with Azure App Service WebSockets + ARR Affinity (single instance) or Azure SignalR Service (multi-instance scale-out) |
| Catalog Caching | `IMemoryCache` via `CatalogCacheService` (5m sliding / 15m absolute, auto-invalidated on CRUD) | Reduces Azure SQL read load for frequently accessed weapon catalog data |
| Static Assets | `MapStaticAssets()` + local `wwwroot/lib/adminlte`, `bootstrap-icons`, & `microsoft-signalr` | Zero external CDN dependencies required for AdminLTE 4, Bootstrap 5, or SignalR client |
| ASP.NET Core Sessions | `AddDistributedMemoryCache()` + `AddSession(...)` (30-min timeout) | Works immediately on single-instance Free F1 / Basic B1 plans; enable **ARR Affinity** (or switch to Redis/SQL distributed cache) if scaling out to multiple instances |
| Schema Initialization | `DbInitializer.InitializeAsync()` runs EF `EnsureCreatedAsync` then creates `dbo.Weapons` & `dbo.MarketplaceEnquiries` if absent | Automatically bootstraps a fresh empty Azure SQL database on first start |

---

## 2. Create & Verify a Microsoft Azure for Students Account

You create and verify your own Azure for Students account directly with Microsoft:

### Eligibility Requirements
- Must be **18 years or older** (or meet local academic eligibility rules).
- Must be enrolled **full-time** in an accredited, degree-granting two- or four-year educational institution.
- Must verify academic status via your **university email address** (e.g., `.edu` / `.edu.pk`) **or** a verified **GitHub Student Developer Pack** account.
- **No credit card is required**. Includes **\$100 in Azure credit** valid for 12 months plus access to free-tier Azure services (such as App Service F1 and the Free Azure SQL Database offer).

### Activation Steps
1. Open [https://azure.microsoft.com/free/students/](https://azure.microsoft.com/free/students/).
2. Click **Start free** and sign in with your personal Microsoft account (or create one).
3. Complete **Academic Verification** by entering your university email address and clicking the verification link sent to your inbox (or authenticating through GitHub Education).
4. Complete the profile details and accept the Azure for Students agreement.
5. Sign in to [https://portal.azure.com](https://portal.azure.com) and verify that **Azure for Students** appears under **Subscriptions**.

---

## 3. Provision Azure SQL Database

Development uses SQL Server LocalDB (`appsettings.Development.json`), which is Windows-local only. Production on Azure requires **Azure SQL Database**:

1. In Azure Portal, search for **SQL databases** → **+ Create**.
2. **Basics**:
   - **Subscription**: `Azure for Students`
   - **Resource group**: Create new → `rg-armsguard`
   - **Database name**: `ArmsGuardDb`
   - **Server**: Click **Create new**:
     - **Server name**: globally unique name (e.g., `sql-armsguard-bsef24m555`)
     - **Location**: choose nearest region (e.g., `UAE North`, `Central India`, or `East US`)
     - **Authentication method**: **Use SQL authentication** (choose a strong admin login and password and store them in a password manager)
   - **Compute + storage**: Choose the **Free Azure SQL Database offer** (if available on your subscription) or **Basic (5 DTU)** to preserve student credits.
3. **Networking**:
   - **Connectivity method**: `Public endpoint`
   - **Allow Azure services and resources to access this server**: **Yes** (mandatory so Azure App Service can connect)
   - **Add current client IP address**: **Yes** (optional, if you connect using SQL Server Management Studio or the Antigravity IDE `mssql` extension)
4. Click **Review + create** → **Create**.
5. Once provisioned, open **ArmsGuardDb** → **Connection strings** → **ADO.NET (SQL authentication)** and copy the connection string. Replace `{your_password}` locally when entering it into Azure App Service settings (recommended flags: `Encrypt=True;TrustServerCertificate=False;ConnectRetryCount=3;`).

---

## 4. Create an Azure App Service (Web App)

1. In Azure Portal, search for **App Services** → **+ Create** → **Web App**.
2. **Basics**:
   - **Subscription**: `Azure for Students`
   - **Resource group**: `rg-armsguard`
   - **Name**: globally unique name (e.g., `armsguard-bsef24m555` → `https://armsguard-bsef24m555.azurewebsites.net`)
   - **Publish**: `Code`
   - **Runtime stack**: `.NET 10 (LTS)` (or `.NET 10`)
   - **Operating System**: `Windows` or `Linux` (both supported)
   - **Region**: same region as `sql-armsguard-*`
   - **Pricing Plan**: **Free F1** (for student evaluation) or **Basic B1**
3. Click **Review + create** → **Create**.

---

## 5. Configure Production Environment Variables & Connection Strings

Never put production connection strings or passwords in `appsettings.json` or `appsettings.Production.json`.

1. Open your Web App in Azure Portal → **Settings** → **Environment variables**.
2. Open the **Connection strings** tab → **+ Add**:
   - **Name**: `DefaultConnection`
   - **Value**: your Azure SQL ADO.NET connection string
   - **Type**: `SQLAzure`
3. Open the **App settings** tab → **+ Add** each key:
   - `ASPNETCORE_ENVIRONMENT` = `Production`
   - `BootstrapAdmin__Email` = `<your-admin-email>`
   - `BootstrapAdmin__Password` = `<StrongPassword!123>` *(min 8 chars, upper, lower, digit, symbol)*
   > Double underscores (`__`) work identically on both Linux and Windows App Service plans.
4. Click **Apply** → **Confirm** to restart the Web App.
5. **Enable WebSockets & ARR Affinity for SignalR** *(important for Deliverable 5)*:
   - Go to **Settings** → **Configuration** → **General settings**.
   - Set **Web sockets** = **On** (required so SignalR uses WebSockets instead of falling back to Long Polling).
   - Keep **ARR affinity** = **On** (ensures sticky sessions for both `IMemoryCache`/Session and single-instance SignalR connections).
   - *(Note: Reuse your existing App Service and Azure SQL Database rather than creating duplicate resources.)*
6. *(Optional)* Under **Monitoring** → **Health check**, enable Health check with Path `/health`.

---

## 6. Publish and Deploy ArmsGuard

### Option A: Visual Studio Publish Wizard (Recommended)
1. Open `ARMSGUARD.sln` in Visual Studio.
2. Right-click the `ARMSGUARD` project → **Publish...**.
3. Select **Azure** → **Azure App Service (Windows)** or **Azure App Service (Linux)**.
4. Sign in with your Azure Student account, choose resource group `rg-armsguard`, and pick your Web App.
5. Click **Finish**, confirm **Configuration = Release** and **Target Framework = net10.0**, then click **Publish**.

### Option B: Antigravity IDE / VS Code Azure App Service Extension
1. Open the **Azure** sidebar panel (powered by the installed `ms-azuretools.vscode-azureappservice` extension) and sign in.
2. Run `dotnet publish .\ARMSGUARD.csproj -p:PublishProfile=ReleaseFolderProfile` to build into `bin\Release\net10.0\publish\`.
3. Right-click your App Service under **App Services** → **Deploy to Web App...** and select `bin\Release\net10.0\publish`.

### Option C: .NET CLI + Azure CLI Zip Deploy
```powershell
dotnet publish .\ARMSGUARD.csproj -p:PublishProfile=ReleaseFolderProfile
Compress-Archive -Path .\bin\Release\net10.0\publish\* -DestinationPath .\armsguard-deploy.zip -Force
az login
az webapp deploy --resource-group rg-armsguard --name <your-app-name> --src-path .\armsguard-deploy.zip --type zip
```
*(Delete `armsguard-deploy.zip` after deployment so no build archive stays in source control.)*

---

## 7. Verify the Deployed Application

Once deployed to `https://<your-app-name>.azurewebsites.net`:

1. **Health Check**: Browse to `/health` → verify HTTP `200 OK` with body `Healthy`.
2. **Public Frontend & View Components**: Open `/` and verify the ArmsGuard public theme loads untouched with live `<vc:catalog-summary />` category counts from Azure SQL.
3. **Sessions**: Open `/Weapon/Catalog`, filter a category, open a weapon's details page, click **Save to session list**, and verify the navbar **Saved (1)** badge and **Recently viewed weapons** strip persist across navigations.
4. **Identity & Role Security**: Verify visiting `/Admin/Dashboard` while signed out redirects to `/Account/Login`, and signing in as a standard `User` redirects to `/Account/AccessDenied`.
5. **AdminLTE Dashboard**: Sign in with your configured `BootstrapAdmin__Email` account and verify all AdminLTE sections:
   - `/Admin/Dashboard` (AdminLTE small-boxes, analytics bars, recent enquiries)
   - `/Admin/Weapons` (Create/Edit/Delete weapon records)
   - `/Admin/Catalog` (Categories, manufacturers, media assets)
   - `/Admin/Enquiries` (Status filter tabs & status updates)
   - `/Admin/Applications` (Licensing management queue)
   - `/Admin/Users` (Identity accounts & role/lockout controls)
   - `/Admin/Settings` (Session diagnostics showing `Production` environment)
6. **Post-Bootstrap Hardening**: After verifying administrator sign-in, remove `BootstrapAdmin__Password` from Azure App Settings (or rotate it).

---

## Troubleshooting

- **HTTP 500.30 / Startup failure**: Open **Monitoring → Log stream** in Azure Portal. Confirm `DefaultConnection` is set under **Connection strings** (`SQLAzure`) and that Azure SQL Firewall allows Azure services.
- **Admin login loop**: Verify you are accessing the site over `https://` (`CookieSecurePolicy.Always` is active in `Production`).
- **Cold-start SQL timeout**: Wait 10–15 seconds if Azure SQL serverless auto-paused and refresh; `EnableRetryOnFailure` handles transient reconnects automatically.
