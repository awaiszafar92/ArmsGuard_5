using ARMSGUARD.Models;
using ARMSGUARD.Repositories.Interfaces;
using ARMSGUARD.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ARMSGUARD.ViewComponents;

public sealed class AdminStatsViewComponent(
    ICatalogCacheService catalogCacheService,
    IMarketplaceEnquiryRepository enquiryRepository,
    UserManager<ApplicationUser> userManager,
    IUserSessionService sessionService) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var cancellationToken = HttpContext.RequestAborted;
        var totalWeapons = await catalogCacheService.GetWeaponCountAsync(cancellationToken);
        var distinctCategories = (await catalogCacheService.GetDistinctCategoriesAsync(cancellationToken)).Count;
        var totalEnquiries = await enquiryRepository.GetCountAsync(cancellationToken);
        var pendingEnquiries = await enquiryRepository.GetPendingCountAsync(cancellationToken);
        var totalUsers = await userManager.Users.CountAsync(cancellationToken);
        var sessionSnapshot = sessionService.GetAdminSessionSnapshot();

        var model = new AdminStatsViewModel(
            TotalWeapons: totalWeapons,
            DistinctCategories: distinctCategories,
            TotalEnquiries: totalEnquiries,
            PendingEnquiries: pendingEnquiries,
            TotalUsers: totalUsers,
            AdminActionsThisSession: sessionSnapshot.ActionsPerformed,
            LastVisitedSection: sessionSnapshot.LastVisitedSection ?? "Dashboard");

        return View(model);
    }
}

public sealed record AdminStatsViewModel(
    int TotalWeapons,
    int DistinctCategories,
    int TotalEnquiries,
    int PendingEnquiries,
    int TotalUsers,
    int AdminActionsThisSession,
    string LastVisitedSection);
