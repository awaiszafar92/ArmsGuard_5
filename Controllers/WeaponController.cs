using ARMSGUARD.Models;
using ARMSGUARD.Repositories.Interfaces;
using ARMSGUARD.Services;
using Microsoft.AspNetCore.Mvc;

namespace ARMSGUARD.Controllers;

public class WeaponController(
    IWeaponRepository weaponRepository,
    ICatalogCacheService catalogCacheService,
    IUserSessionService sessionService) : Controller
{
    public async Task<IActionResult> Catalog(string? term = null, string? category = null, string? manufacturer = null, CancellationToken cancellationToken = default)
    {
        CatalogFilterSessionState activeFilters;
        if (term is not null || category is not null || manufacturer is not null)
        {
            activeFilters = new CatalogFilterSessionState(
                string.IsNullOrWhiteSpace(term) ? null : term.Trim(),
                string.IsNullOrWhiteSpace(category) ? null : category.Trim(),
                string.IsNullOrWhiteSpace(manufacturer) ? null : manufacturer.Trim());
            sessionService.SaveCatalogFilters(activeFilters);
        }
        else
        {
            activeFilters = sessionService.GetCatalogFilters();
        }

        var weapons = activeFilters.HasActiveFilters
            ? await weaponRepository.SearchAsync(activeFilters.Term, activeFilters.Category, activeFilters.Manufacturer, cancellationToken)
            : await catalogCacheService.GetAllWeaponsAsync(cancellationToken);

        var categories = await catalogCacheService.GetDistinctCategoriesAsync(cancellationToken);
        var manufacturers = await catalogCacheService.GetDistinctManufacturersAsync(cancellationToken);
        var savedIds = sessionService.GetSavedWeapons()
            .Select(item => item.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var model = new WeaponCatalogViewModel
        {
            Weapons = weapons,
            Categories = categories,
            Manufacturers = manufacturers,
            ActiveFilters = activeFilters,
            SavedWeaponIds = savedIds
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Search(string? term, string? category, string? manufacturer, CancellationToken cancellationToken)
    {
        if (term?.Length > 120 || category?.Length > 80 || manufacturer?.Length > 120)
        {
            return BadRequest(new { message = "Search filters exceed the allowed length." });
        }

        var filters = new CatalogFilterSessionState(
            string.IsNullOrWhiteSpace(term) ? null : term.Trim(),
            string.IsNullOrWhiteSpace(category) ? null : category.Trim(),
            string.IsNullOrWhiteSpace(manufacturer) ? null : manufacturer.Trim());
        sessionService.SaveCatalogFilters(filters);

        var weapons = filters.HasActiveFilters
            ? await weaponRepository.SearchAsync(term, category, manufacturer, cancellationToken)
            : await catalogCacheService.GetAllWeaponsAsync(cancellationToken);

        var results = weapons.Select(weapon => new
        {
            weapon.WeaponId,
            weapon.Name,
            weapon.Category,
            weapon.Manufacturer,
            weapon.Description,
            weapon.ImagePath,
            DetailsUrl = Url.Action(nameof(Details), new { id = weapon.WeaponId })
        });

        return Json(results);
    }

    public async Task<IActionResult> Details(string? id, CancellationToken cancellationToken)
    {
        WeaponItem? details = null;
        string? recordId = null;

        if (int.TryParse(id, out var weaponId) && weaponId > 0)
        {
            var weapon = await catalogCacheService.GetWeaponByIdAsync(weaponId, cancellationToken);
            if (weapon is null)
            {
                return NotFound();
            }

            recordId = weapon.WeaponId.ToString();
            var catalogItem = WeaponCatalog.Items.FirstOrDefault(item =>
                string.Equals(item.Name, weapon.Name, StringComparison.OrdinalIgnoreCase));
            details = catalogItem is null
                ? new WeaponItem(recordId, weapon.Name, weapon.Manufacturer, weapon.Category, "Reference record", "Not specified", "General information", weapon.ImagePath, weapon.Description,
                    "Follow the manufacturer's safety instructions and applicable safe-handling guidance.",
                    "Verify all requirements with qualified local authorities before acquiring or possessing regulated items.")
                : catalogItem with { Id = recordId, Name = weapon.Name, Manufacturer = weapon.Manufacturer, Category = weapon.Category, Image = weapon.ImagePath, Description = weapon.Description };
        }
        else if (!string.IsNullOrWhiteSpace(id))
        {
            var sample = WeaponCatalog.Items.FirstOrDefault(item => item.Id == id);
            if (sample is null)
            {
                return NotFound();
            }

            var dbMatch = await weaponRepository.GetByNameAsync(sample.Name, cancellationToken);
            recordId = dbMatch is not null ? dbMatch.WeaponId.ToString() : sample.Id;
            details = dbMatch is not null
                ? sample with { Id = recordId, Name = dbMatch.Name, Manufacturer = dbMatch.Manufacturer, Category = dbMatch.Category, Image = dbMatch.ImagePath, Description = dbMatch.Description }
                : sample;
        }

        if (details is null || recordId is null)
        {
            return NotFound();
        }

        sessionService.RecordWeaponView(new RecentWeaponSessionItem(
            recordId,
            details.Name,
            details.Category,
            details.Manufacturer,
            details.Image,
            DateTime.UtcNow));

        ViewData["IsSavedInSession"] = sessionService.IsWeaponSaved(recordId);
        return View(details);
    }

    public IActionResult Saved()
    {
        var saved = sessionService.GetSavedWeapons();
        return View(saved);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleSaved(string? id, string? returnUrl, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return BadRequest();
        }

        SavedWeaponSessionItem? item = null;
        if (int.TryParse(id, out var weaponId) && weaponId > 0)
        {
            var weapon = await catalogCacheService.GetWeaponByIdAsync(weaponId, cancellationToken);
            if (weapon is not null)
            {
                item = new SavedWeaponSessionItem(
                    weapon.WeaponId.ToString(),
                    weapon.Name,
                    weapon.Category,
                    weapon.Manufacturer,
                    weapon.ImagePath,
                    DateTime.UtcNow);
            }
        }
        else
        {
            var sample = WeaponCatalog.Items.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
            if (sample is not null)
            {
                item = new SavedWeaponSessionItem(
                    sample.Id,
                    sample.Name,
                    sample.Category,
                    sample.Manufacturer,
                    sample.Image,
                    DateTime.UtcNow);
            }
        }

        if (item is null)
        {
            return NotFound();
        }

        var isSaved = sessionService.ToggleSavedWeapon(item);
        TempData["SessionMessage"] = isSaved
            ? $"Saved \"{item.Name}\" to your session reference list."
            : $"Removed \"{item.Name}\" from your session reference list.";

        return Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl!)
            : RedirectToAction(nameof(Details), new { id = item.Id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult RemoveSaved(string? id)
    {
        if (!string.IsNullOrWhiteSpace(id))
        {
            sessionService.RemoveSavedWeapon(id);
            TempData["SessionMessage"] = "Removed item from your session reference list.";
        }

        return RedirectToAction(nameof(Saved));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult ClearSaved()
    {
        sessionService.ClearSavedWeapons();
        TempData["SessionMessage"] = "Cleared your session reference list.";
        return RedirectToAction(nameof(Saved));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult ClearRecentHistory(string? returnUrl = null)
    {
        sessionService.ClearRecentlyViewedWeapons();
        TempData["SessionMessage"] = "Cleared your recently viewed history for this session.";
        return Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl!)
            : RedirectToAction(nameof(Catalog));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult ClearFilters()
    {
        sessionService.ClearCatalogFilters();
        return RedirectToAction(nameof(Catalog));
    }
}
