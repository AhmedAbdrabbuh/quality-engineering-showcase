using Microsoft.Playwright;

namespace QeShowcase.Pages;

public class InventoryPage
{
    private readonly IPage _page;

    public InventoryPage(IPage page) => _page = page;

    public ILocator Title => _page.Locator("[data-test=title]");
    public ILocator CartBadge => _page.Locator("[data-test=shopping-cart-badge]");
    private ILocator Prices => _page.Locator("[data-test=inventory-item-price]");

    public async Task AddToCartAsync(string productSlug) =>
        await _page.Locator($"[data-test=add-to-cart-{productSlug}]").ClickAsync();

    public async Task SortAsync(string option) =>
        await _page.Locator("[data-test=product-sort-container]").SelectOptionAsync(option);

    // LINQ practice: turn "$29.99" strings into decimals.
    public async Task<List<decimal>> GetPricesAsync()
    {
        var texts = await Prices.AllInnerTextsAsync();
        return texts.Select(t => decimal.Parse(t.TrimStart('$'))).ToList();
    }
}
