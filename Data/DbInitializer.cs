using ARMSGUARD.Models;
using ARMSGUARD.Repositories.Interfaces;
using Dapper;
using Microsoft.AspNetCore.Identity;

namespace ARMSGUARD.Data;

public sealed class DbInitializer(
    ApplicationDbContext dbContext,
    IDbConnectionFactory connectionFactory,
    RoleManager<IdentityRole> roleManager,
    UserManager<ApplicationUser> userManager,
    IConfiguration configuration,
    ILogger<DbInitializer> logger)
{
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await dbContext.Database.EnsureCreatedAsync(cancellationToken);
        await InitializeWeaponsAsync(cancellationToken);
        await InitializeMarketplaceEnquiriesAsync(cancellationToken);

        foreach (var roleName in new[] { IdentityRoles.Administrator, IdentityRoles.User })
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                var result = await roleManager.CreateAsync(new IdentityRole(roleName));
                if (!result.Succeeded)
                {
                    throw new InvalidOperationException($"Unable to create the {roleName} role: {string.Join(", ", result.Errors.Select(error => error.Description))}");
                }
            }
        }

        var adminEmail = configuration["BootstrapAdmin:Email"];
        var adminPassword = configuration["BootstrapAdmin:Password"];
        if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword))
        {
            logger.LogInformation("Administrator seeding was skipped. Configure BootstrapAdmin:Email and BootstrapAdmin:Password to provision an administrator.");
            return;
        }

        var admin = await userManager.FindByEmailAsync(adminEmail);
        if (admin is null)
        {
            admin = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                EmailConfirmed = true,
                FullName = "ArmsGuard Administrator"
            };
            var result = await userManager.CreateAsync(admin, adminPassword);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException($"Unable to create the configured administrator: {string.Join(", ", result.Errors.Select(error => error.Description))}");
            }
        }

        if (!await userManager.IsInRoleAsync(admin, IdentityRoles.Administrator))
        {
            var result = await userManager.AddToRoleAsync(admin, IdentityRoles.Administrator);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException($"Unable to assign the Administrator role: {string.Join(", ", result.Errors.Select(error => error.Description))}");
            }
        }
    }

    private async Task InitializeWeaponsAsync(CancellationToken cancellationToken)
    {
        const string createTableSql = """
            IF OBJECT_ID(N'dbo.Weapons', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.Weapons
                (
                    WeaponId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Weapons PRIMARY KEY,
                    Name NVARCHAR(120) NOT NULL CONSTRAINT UQ_Weapons_Name UNIQUE,
                    Category NVARCHAR(80) NOT NULL,
                    Manufacturer NVARCHAR(120) NOT NULL,
                    Description NVARCHAR(2000) NOT NULL,
                    ImagePath NVARCHAR(500) NOT NULL,
                    CreatedDate DATETIME2 NOT NULL CONSTRAINT DF_Weapons_CreatedDate DEFAULT SYSUTCDATETIME()
                );
            END;
            """;

        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(createTableSql, cancellationToken: cancellationToken));

        var rowCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM dbo.Weapons;",
            cancellationToken: cancellationToken));
        if (rowCount != 0)
        {
            return;
        }

        const string insertSql = """
            INSERT INTO dbo.Weapons (Name, Category, Manufacturer, Description, ImagePath, CreatedDate)
            VALUES (@Name, @Category, @Manufacturer, @Description, @ImagePath, @CreatedDate);
            """;

        foreach (var item in WeaponCatalog.Items)
        {
            await connection.ExecuteAsync(new CommandDefinition(insertSql, new
            {
                item.Name,
                item.Category,
                item.Manufacturer,
                item.Description,
                ImagePath = item.Image,
                CreatedDate = DateTime.UtcNow
            }, cancellationToken: cancellationToken));
        }
    }

    private async Task InitializeMarketplaceEnquiriesAsync(CancellationToken cancellationToken)
    {
        const string createTableSql = """
            IF OBJECT_ID(N'dbo.MarketplaceEnquiries', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.MarketplaceEnquiries
                (
                    EnquiryId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_MarketplaceEnquiries PRIMARY KEY,
                    ItemName NVARCHAR(120) NOT NULL,
                    RequesterEmail NVARCHAR(256) NOT NULL,
                    Status NVARCHAR(40) NOT NULL CONSTRAINT DF_MarketplaceEnquiries_Status DEFAULT N'Submitted',
                    CreatedDate DATETIME2 NOT NULL
                );
            END;
            """;

        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(createTableSql, cancellationToken: cancellationToken));
    }
}
