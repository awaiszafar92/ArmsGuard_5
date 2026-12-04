using ARMSGUARD.Authorization;
using ARMSGUARD.Models;
using ARMSGUARD.Repositories.Interfaces;
using ARMSGUARD.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace ARMSGUARD.Controllers;

public class MarketplaceController(
    IMarketplaceEnquiryRepository enquiryRepository,
    IWeaponRepository weaponRepository,
    ICatalogCacheService catalogCacheService,
    IRealtimeNotifier realtimeNotifier,
    UserManager<ApplicationUser> userManager,
    IUserSessionService sessionService) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var weapons = await catalogCacheService.GetAllWeaponsAsync(cancellationToken);
        var categories = await catalogCacheService.GetDistinctCategoriesAsync(cancellationToken);
        IReadOnlyList<MarketplaceEnquiry> userEnquiries = [];

        if (User.Identity?.IsAuthenticated == true)
        {
            var user = await userManager.GetUserAsync(User);
            if (!string.IsNullOrWhiteSpace(user?.Email))
            {
                userEnquiries = await enquiryRepository.GetByRequesterEmailAsync(user.Email, cancellationToken);
            }
        }

        var savedIds = sessionService.GetSavedWeapons()
            .Select(item => item.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var model = new MarketplaceIndexViewModel
        {
            Weapons = weapons,
            Categories = categories,
            UserEnquiries = userEnquiries,
            SavedWeaponIds = savedIds
        };

        return View(model);
    }

    [HttpPost, Authorize(Policy = ArmsGuardPolicies.RequireAuthenticatedMember), ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateEnquiry(string? itemName, string? returnUrl, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(itemName) || itemName.Length > 120)
        {
            return BadRequest();
        }

        var weapon = await weaponRepository.GetByNameAsync(itemName.Trim(), cancellationToken);
        if (weapon is null)
        {
            return NotFound();
        }

        var user = await userManager.GetUserAsync(User);
        if (string.IsNullOrWhiteSpace(user?.Email))
        {
            return Forbid();
        }

        var newId = await enquiryRepository.AddAsync(new MarketplaceEnquiry
        {
            ItemName = weapon.Name,
            RequesterEmail = user.Email,
            Status = MarketplaceEnquiryStatuses.Submitted,
            CreatedDate = DateTime.UtcNow
        }, cancellationToken);

        var pendingCount = await enquiryRepository.GetPendingCountAsync(cancellationToken);
        await realtimeNotifier.NotifyEnquiryCreatedAsync(
            newId,
            weapon.Name,
            MarketplaceEnquiryStatuses.Submitted,
            pendingCount,
            cancellationToken);

        TempData["EnquiryMessage"] = $"Your enquiry for \"{weapon.Name}\" was submitted for administrative review.";
        return Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl!)
            : RedirectToAction(nameof(Index));
    }
}
