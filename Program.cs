using ARMSGUARD.Authorization;
using ARMSGUARD.Data;
using ARMSGUARD.Hubs;
using ARMSGUARD.Models;
using ARMSGUARD.Repositories.Implementations;
using ARMSGUARD.Repositories.Interfaces;
using ARMSGUARD.Services;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddMemoryCache();
builder.Services.AddSignalR(options =>
{
    options.EnableDetailedErrors = builder.Environment.IsDevelopment();
    options.KeepAliveInterval = TimeSpan.FromSeconds(15);
    options.ClientTimeoutInterval = TimeSpan.FromSeconds(30);
});

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Configure the DefaultConnection connection string before starting ArmsGuard.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString, sqlOptions =>
        sqlOptions.EnableRetryOnFailure(
            maxRetryCount: 5,
            maxRetryDelay: TimeSpan.FromSeconds(10),
            errorNumbersToAdd: null)));

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

// Role-based and policy-based authorization
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(ArmsGuardPolicies.RequireAdministrator, policy =>
        policy.RequireAuthenticatedUser()
              .RequireRole(IdentityRoles.Administrator));

    options.AddPolicy(ArmsGuardPolicies.RequireAuthenticatedMember, policy =>
        policy.RequireAuthenticatedUser()
              .RequireRole(IdentityRoles.User, IdentityRoles.Administrator));

    options.AddPolicy(ArmsGuardPolicies.CanManageCatalog, policy =>
        policy.RequireAuthenticatedUser()
              .RequireRole(IdentityRoles.Administrator));

    options.AddPolicy(ArmsGuardPolicies.CanManageUsers, policy =>
        policy.RequireAuthenticatedUser()
              .RequireRole(IdentityRoles.Administrator));

    options.AddPolicy(ArmsGuardPolicies.CanViewAdminRealtime, policy =>
        policy.RequireAuthenticatedUser()
              .RequireRole(IdentityRoles.Administrator));
});

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.Cookie.Name = "ArmsGuard.Identity";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;

    // Return proper 401/403 status codes for SignalR hub negotiations instead of HTML redirects
    options.Events.OnRedirectToLogin = context =>
    {
        if (context.Request.Path.StartsWithSegments("/hubs", StringComparison.OrdinalIgnoreCase))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        }

        context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };

    options.Events.OnRedirectToAccessDenied = context =>
    {
        if (context.Request.Path.StartsWithSegments("/hubs", StringComparison.OrdinalIgnoreCase))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        }

        context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
});

// ASP.NET Core Sessions
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.Cookie.Name = "ArmsGuard.Session";
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
});
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IUserSessionService, UserSessionService>();

// Reverse-proxy support for Azure App Service / IIS
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// Database connection factory, health check, initializer, and Entity-Specific Repositories
builder.Services.AddSingleton<IDbConnectionFactory, SqlConnectionFactory>();
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("sql_database");
builder.Services.AddScoped<DbInitializer>();

builder.Services.AddScoped<IDapperEntityMap<Weapon>, WeaponDapperEntityMap>();
builder.Services.AddScoped<IWeaponRepository, WeaponRepository>();
builder.Services.AddScoped<IGenericRepository<Weapon>>(serviceProvider =>
    serviceProvider.GetRequiredService<IWeaponRepository>());

builder.Services.AddScoped<IDapperEntityMap<MarketplaceEnquiry>, MarketplaceEnquiryDapperEntityMap>();
builder.Services.AddScoped<IMarketplaceEnquiryRepository, MarketplaceEnquiryRepository>();
builder.Services.AddScoped<IGenericRepository<MarketplaceEnquiry>>(serviceProvider =>
    serviceProvider.GetRequiredService<IMarketplaceEnquiryRepository>());

// Caching and SignalR real-time notification services
builder.Services.AddSingleton<CatalogCacheMetrics>();
builder.Services.AddScoped<ICatalogCacheService, CatalogCacheService>();
builder.Services.AddScoped<IRealtimeNotifier, SignalRRealtimeNotifier>();

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<DbInitializer>().InitializeAsync();
}

app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapHealthChecks("/health");
app.MapHub<AdminActivityHub>("/hubs/admin-activity");
app.MapHub<CatalogUpdatesHub>("/hubs/catalog-updates");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
