using ARMSGUARD.Services;
using Microsoft.AspNetCore.Mvc;

namespace ARMSGUARD.ViewComponents;

public sealed class CatalogSummaryViewComponent(ICatalogCacheService catalogCacheService) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var categoryCounts = await catalogCacheService.GetCategoryCountsAsync(HttpContext.RequestAborted);
        var totalCount = categoryCounts.Values.Sum();

        var model = new CatalogSummaryViewModel(
            totalCount,
            categoryCounts
                .Select((pair, index) => new CatalogCategorySummaryItem(index + 1, pair.Key, pair.Value))
                .ToList());

        return View(model);
    }
}

public sealed record CatalogSummaryViewModel(
    int TotalWeapons,
    IReadOnlyList<CatalogCategorySummaryItem> Categories);

public sealed record CatalogCategorySummaryItem(
    int Index,
    string Name,
    int Count);
