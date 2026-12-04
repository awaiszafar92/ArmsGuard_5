using System.Runtime.InteropServices;
using ARMSGUARD.Authorization;
using ARMSGUARD.Data;
using ARMSGUARD.Hubs;
using ARMSGUARD.Models;
using ARMSGUARD.Repositories.Interfaces;
using ARMSGUARD.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ARMSGUARD.Controllers;

[Authorize(Policy = ArmsGuardPolicies.RequireAdministrator)]
public class AdminController(
    IWeaponRepository weaponRepository,
    IMarketplaceEnquiryRepository enquiryRepository,
    ICatalogCacheService catalogCacheService,
    IRealtimeNotifier realtimeNotifier,
    UserManager<ApplicationUser> userManager,
    IUserSessionService sessionService,
    IWebHostEnvironment environment,
    IConfiguration configuration) : Controller
{
    private static readonly (string Path, string Label)[] StandardCatalogImages =
    [
        ("/images/catalog-handgun.svg", "Handgun Illustration"),
        ("/images/catalog-rifle.svg", "Rifle Illustration"),
        ("/images/catalog-shotgun.svg", "Shotgun Illustration"),
        ("/images/catalog-historical.svg", "Historical Illustration")
    ];

    public IActionResult Index() => RedirectToAction(nameof(Dashboard));

    public async Task<IActionResult> Dashboard(CancellationToken cancellationToken)
    {
        sessionService.RecordAdminVisit("Dashboard");
        var model = new AdminDashboardViewModel
        {
            Weapons = await weaponRepository.GetRecentAsync(5, cancellationToken),
            Enquiries = await enquiryRepository.GetRecentAsync(5, cancellationToken),
            CategoryCounts = await catalogCacheService.GetCategoryCountsAsync(cancellationToken),
            EnquiryStatusCounts = await enquiryRepository.GetStatusCountsAsync(cancellationToken),
            SessionSnapshot = sessionService.GetAdminSessionSnapshot(),
            CacheDiagnostics = catalogCacheService.GetDiagnostics(),
            ConnectedAdmins = AdminActivityHub.ConnectedAdmins
        };
        return View(model);
    }

    [Authorize(Policy = ArmsGuardPolicies.CanManageCatalog)]
    public async Task<IActionResult> Weapons(string? q = null, string? category = null, CancellationToken cancellationToken = default)
    {
        sessionService.RecordAdminVisit("Weapon Management");
        var weapons = string.IsNullOrWhiteSpace(q) && string.IsNullOrWhiteSpace(category)
            ? await catalogCacheService.GetAllWeaponsAsync(cancellationToken)
            : await weaponRepository.SearchAsync(q, category, null, cancellationToken);

        var model = new AdminWeaponsViewModel
        {
            Weapons = weapons,
            Categories = await catalogCacheService.GetDistinctCategoriesAsync(cancellationToken),
            SearchTerm = q,
            SelectedCategory = category
        };
        return View(model);
    }

    [Authorize(Policy = ArmsGuardPolicies.CanManageCatalog)]
    public async Task<IActionResult> Catalog(CancellationToken cancellationToken)
    {
        sessionService.RecordAdminVisit("Catalog Management");
        var weapons = await catalogCacheService.GetAllWeaponsAsync(cancellationToken);
        var categoryCounts = await catalogCacheService.GetCategoryCountsAsync(cancellationToken);

        var manufacturers = weapons
            .GroupBy(w => w.Manufacturer, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => new CatalogManufacturerSummary(
                g.First().Manufacturer,
                g.Count(),
                g.Select(w => w.Category).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(c => c).ToList()))
            .ToList();

        var mediaAssets = StandardCatalogImages
            .Select(asset => new CatalogMediaAssetSummary(
                asset.Path,
                asset.Label,
                weapons.Count(w => string.Equals(w.ImagePath, asset.Path, StringComparison.OrdinalIgnoreCase))))
            .ToList();

        var model = new AdminCatalogViewModel
        {
            TotalWeapons = weapons.Count,
            CategoryCounts = categoryCounts,
            Manufacturers = manufacturers,
            MediaAssets = mediaAssets,
            Weapons = weapons,
            CacheDiagnostics = catalogCacheService.GetDiagnostics()
        };

        return View(model);
    }

    public async Task<IActionResult> Enquiries(string? status = null, CancellationToken cancellationToken = default)
    {
        sessionService.RecordAdminVisit("Marketplace Enquiries");
        var validStatus = MarketplaceEnquiryStatuses.IsValid(status) ? status : null;
        var enquiries = validStatus is null
            ? await enquiryRepository.GetAllAsync(cancellationToken)
            : await enquiryRepository.GetByStatusAsync(validStatus, cancellationToken);

        var statusCounts = await enquiryRepository.GetStatusCountsAsync(cancellationToken);
        var model = new AdminEnquiriesViewModel
        {
            Enquiries = enquiries.OrderByDescending(item => item.CreatedDate).ToList(),
            StatusCounts = statusCounts,
            SelectedStatus = validStatus,
            TotalCount = statusCounts.Values.Sum()
        };
        return View(model);
    }

    [Authorize(Policy = ArmsGuardPolicies.CanManageUsers)]
    public async Task<IActionResult> Users(CancellationToken cancellationToken)
    {
        sessionService.RecordAdminVisit("User Management");
        var currentUserId = userManager.GetUserId(User) ?? string.Empty;
        var users = await userManager.Users
            .OrderBy(user => user.Email)
            .ToListAsync(cancellationToken);

        var rows = new List<AdminUserRowViewModel>(users.Count);
        foreach (var user in users)
        {
            var roles = await userManager.GetRolesAsync(user);
            var isLockedOut = user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTimeOffset.UtcNow;
            rows.Add(new AdminUserRowViewModel(
                Id: user.Id,
                FullName: user.FullName,
                Email: user.Email ?? user.UserName ?? string.Empty,
                Roles: roles.ToList(),
                IsAdministrator: roles.Contains(IdentityRoles.Administrator),
                EmailConfirmed: user.EmailConfirmed,
                IsLockedOut: isLockedOut,
                LockoutEnd: user.LockoutEnd));
        }

        return View(new AdminUsersViewModel
        {
            Users = rows,
            CurrentUserId = currentUserId
        });
    }

    public IActionResult Applications()
    {
        sessionService.RecordAdminVisit("Licensing Management");
        return View();
    }

    public IActionResult Licensing()
    {
        sessionService.RecordAdminVisit("Licensing Management");
        return View(nameof(Applications));
    }

    public async Task<IActionResult> Settings(CancellationToken cancellationToken)
    {
        sessionService.RecordAdminVisit("Session & System");
        var model = new AdminSettingsViewModel
        {
            SessionSnapshot = sessionService.GetAdminSessionSnapshot(),
            CacheDiagnostics = catalogCacheService.GetDiagnostics(),
            ConnectedAdmins = AdminActivityHub.ConnectedAdmins,
            EnvironmentName = environment.EnvironmentName,
            DotNetVersion = RuntimeInformation.FrameworkDescription,
            WeaponCount = await catalogCacheService.GetWeaponCountAsync(cancellationToken),
            EnquiryCount = await enquiryRepository.GetCountAsync(cancellationToken),
            UserCount = await userManager.Users.CountAsync(cancellationToken),
            HasDefaultConnection = !string.IsNullOrWhiteSpace(configuration.GetConnectionString("DefaultConnection"))
        };
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult ResetAdminSession()
    {
        var currentEmail = User.Identity?.Name ?? string.Empty;
        sessionService.ClearSession();
        sessionService.RecordLogin(currentEmail, currentEmail, IdentityRoles.Administrator);
        sessionService.RecordAdminVisit("Session & System");
        TempData["AdminMessage"] = "Session history, saved list, and admin action counters were reset.";
        return RedirectToAction(nameof(Settings));
    }

    [HttpPost, Authorize(Policy = ArmsGuardPolicies.CanManageCatalog), ValidateAntiForgeryToken]
    public async Task<IActionResult> ClearCatalogCache(string? returnAction = null, CancellationToken cancellationToken = default)
    {
        catalogCacheService.InvalidateCatalogCache();
        sessionService.IncrementAdminAction();
        var diagnostics = catalogCacheService.GetDiagnostics();
        await realtimeNotifier.NotifyCacheInvalidatedAsync(diagnostics.InvalidationCount, cancellationToken);
        TempData["AdminMessage"] = "In-memory catalog cache cleared. Fresh records will load on the next request.";
        return string.Equals(returnAction, nameof(Catalog), StringComparison.OrdinalIgnoreCase)
            ? RedirectToAction(nameof(Catalog))
            : RedirectToAction(nameof(Settings));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateEnquiry(int id, string? status, string? filterStatus = null, CancellationToken cancellationToken = default)
    {
        if (id <= 0 || !MarketplaceEnquiryStatuses.IsValid(status))
        {
            return BadRequest();
        }

        var enquiry = await enquiryRepository.GetByIdAsync(id, cancellationToken);
        if (enquiry is null)
        {
            return NotFound();
        }

        enquiry.Status = status!;
        await enquiryRepository.UpdateAsync(enquiry, cancellationToken);
        sessionService.IncrementAdminAction();

        var pendingCount = await enquiryRepository.GetPendingCountAsync(cancellationToken);
        await realtimeNotifier.NotifyEnquiryUpdatedAsync(enquiry.EnquiryId, enquiry.ItemName, enquiry.Status, pendingCount, cancellationToken);

        TempData["AdminMessage"] = $"Enquiry for \"{enquiry.ItemName}\" updated to {enquiry.Status}.";
        return RedirectToAction(nameof(Enquiries), new { status = filterStatus });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteEnquiry(int id, string? filterStatus = null, CancellationToken cancellationToken = default)
    {
        if (id <= 0)
        {
            return BadRequest();
        }

        await enquiryRepository.DeleteAsync(id, cancellationToken);
        sessionService.IncrementAdminAction();

        var pendingCount = await enquiryRepository.GetPendingCountAsync(cancellationToken);
        await realtimeNotifier.NotifyEnquiryDeletedAsync(id, pendingCount, cancellationToken);

        TempData["AdminMessage"] = "Marketplace enquiry deleted.";
        return RedirectToAction(nameof(Enquiries), new { status = filterStatus });
    }

    [HttpPost, Authorize(Policy = ArmsGuardPolicies.CanManageCatalog), ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AdminWeaponsViewModel model, CancellationToken cancellationToken)
    {
        var weapon = model.NewWeapon;
        if (!ModelState.IsValid)
        {
            return await WeaponsWithErrorsAsync(weapon, cancellationToken);
        }

        weapon.CreatedDate = DateTime.UtcNow;
        try
        {
            var newId = await weaponRepository.AddAsync(weapon, cancellationToken);
            catalogCacheService.InvalidateCatalogCache(newId);
            sessionService.IncrementAdminAction();

            var totalWeapons = await catalogCacheService.GetWeaponCountAsync(cancellationToken);
            await realtimeNotifier.NotifyCatalogChangedAsync("Added", weapon.Name, weapon.Category, totalWeapons, cancellationToken);

            TempData["AdminMessage"] = $"Weapon record \"{weapon.Name}\" added and catalog cache refreshed.";
        }
        catch (SqlException exception) when (exception.Number is 2601 or 2627)
        {
            ModelState.AddModelError("NewWeapon.Name", "A weapon record with this name already exists.");
            return await WeaponsWithErrorsAsync(weapon, cancellationToken);
        }

        return RedirectToAction(nameof(Weapons));
    }

    [HttpPost, Authorize(Policy = ArmsGuardPolicies.CanManageCatalog), ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(Weapon weapon, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            TempData["AdminError"] = "The weapon record is invalid. Correct its fields and try again.";
            return RedirectToAction(nameof(Weapons));
        }

        var existing = await weaponRepository.GetByIdAsync(weapon.WeaponId, cancellationToken);
        if (existing is null)
        {
            return NotFound();
        }

        existing.Name = weapon.Name.Trim();
        existing.Category = weapon.Category.Trim();
        existing.Manufacturer = weapon.Manufacturer.Trim();
        existing.Description = weapon.Description.Trim();
        existing.ImagePath = weapon.ImagePath.Trim();
        try
        {
            await weaponRepository.UpdateAsync(existing, cancellationToken);
            catalogCacheService.InvalidateCatalogCache(existing.WeaponId);
            sessionService.IncrementAdminAction();

            var totalWeapons = await catalogCacheService.GetWeaponCountAsync(cancellationToken);
            await realtimeNotifier.NotifyCatalogChangedAsync("Updated", existing.Name, existing.Category, totalWeapons, cancellationToken);

            TempData["AdminMessage"] = $"Weapon record \"{existing.Name}\" updated and catalog cache refreshed.";
        }
        catch (SqlException exception) when (exception.Number is 2601 or 2627)
        {
            TempData["AdminError"] = "A weapon record with this name already exists.";
        }

        return RedirectToAction(nameof(Weapons));
    }

    [HttpPost, Authorize(Policy = ArmsGuardPolicies.CanManageCatalog), ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        if (id <= 0)
        {
            return BadRequest();
        }

        var existing = await weaponRepository.GetByIdAsync(id, cancellationToken);
        await weaponRepository.DeleteAsync(id, cancellationToken);
        catalogCacheService.InvalidateCatalogCache(id);
        sessionService.IncrementAdminAction();

        var totalWeapons = await catalogCacheService.GetWeaponCountAsync(cancellationToken);
        await realtimeNotifier.NotifyCatalogChangedAsync(
            "Deleted",
            existing?.Name ?? $"Record #{id}",
            existing?.Category ?? "Catalog",
            totalWeapons,
            cancellationToken);

        TempData["AdminMessage"] = "Weapon record deleted and catalog cache refreshed.";
        return RedirectToAction(nameof(Weapons));
    }

    [HttpPost, Authorize(Policy = ArmsGuardPolicies.CanManageUsers), ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleAdminRole(string? userId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return BadRequest();
        }

        var currentUserId = userManager.GetUserId(User);
        if (string.Equals(userId, currentUserId, StringComparison.Ordinal))
        {
            TempData["AdminError"] = "You cannot remove your own Administrator role while signed in.";
            return RedirectToAction(nameof(Users));
        }

        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return NotFound();
        }

        var isAdmin = await userManager.IsInRoleAsync(user, IdentityRoles.Administrator);
        var result = isAdmin
            ? await userManager.RemoveFromRoleAsync(user, IdentityRoles.Administrator)
            : await userManager.AddToRoleAsync(user, IdentityRoles.Administrator);

        if (result.Succeeded)
        {
            if (!await userManager.IsInRoleAsync(user, IdentityRoles.User))
            {
                await userManager.AddToRoleAsync(user, IdentityRoles.User);
            }

            sessionService.IncrementAdminAction();
            await realtimeNotifier.NotifyUserAccessUpdatedAsync(
                isAdmin ? "Administrator role revoked for an account." : "Administrator role granted to an account.",
                cancellationToken);
            TempData["AdminMessage"] = isAdmin
                ? $"Removed Administrator role from {user.Email}."
                : $"Granted Administrator role to {user.Email}.";
        }
        else
        {
            TempData["AdminError"] = string.Join(" ", result.Errors.Select(error => error.Description));
        }

        return RedirectToAction(nameof(Users));
    }

    [HttpPost, Authorize(Policy = ArmsGuardPolicies.CanManageUsers), ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleUserLockout(string? userId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return BadRequest();
        }

        var currentUserId = userManager.GetUserId(User);
        if (string.Equals(userId, currentUserId, StringComparison.Ordinal))
        {
            TempData["AdminError"] = "You cannot lock your own currently signed-in account.";
            return RedirectToAction(nameof(Users));
        }

        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return NotFound();
        }

        var currentlyLocked = user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTimeOffset.UtcNow;
        await userManager.SetLockoutEnabledAsync(user, true);
        var result = await userManager.SetLockoutEndDateAsync(
            user,
            currentlyLocked ? null : DateTimeOffset.UtcNow.AddDays(30));

        if (result.Succeeded)
        {
            sessionService.IncrementAdminAction();
            await realtimeNotifier.NotifyUserAccessUpdatedAsync(
                currentlyLocked ? "A user account was unlocked." : "A user account was locked for 30 days.",
                cancellationToken);
            TempData["AdminMessage"] = currentlyLocked
                ? $"Unlocked account {user.Email}."
                : $"Locked account {user.Email} for 30 days.";
        }
        else
        {
            TempData["AdminError"] = string.Join(" ", result.Errors.Select(error => error.Description));
        }

        return RedirectToAction(nameof(Users));
    }

    private async Task<IActionResult> WeaponsWithErrorsAsync(Weapon weapon, CancellationToken cancellationToken)
    {
        var model = new AdminWeaponsViewModel
        {
            Weapons = await catalogCacheService.GetAllWeaponsAsync(cancellationToken),
            Categories = await catalogCacheService.GetDistinctCategoriesAsync(cancellationToken),
            NewWeapon = weapon
        };
        ViewData["OpenAddWeaponForm"] = true;
        return View(nameof(Weapons), model);
    }
}
