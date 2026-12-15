using Microsoft.Playwright;

namespace QeShowcase.Pages;

// Covers the cart and the three checkout steps: details, overview, complete.
public class CheckoutPage
{
    private readonly IPage _page;

    public CheckoutPage(IPage page) => _page = page;

    // Cart
    private ILocator CartLink => _page.Locator("[data-test=shopping-cart-link]");
    private ILocator CheckoutButton => _page.Locator("[data-test=checkout]");
    public ILocator CartItems => _page.Locator("[data-test=inventory-item]");

    // Step 1: your information
    private ILocator FirstName => _page.Locator("[data-test=firstName]");
    private ILocator LastName => _page.Locator("[data-test=lastName]");
    private ILocator PostalCode => _page.Locator("[data-test=postalCode]");
    private ILocator ContinueButton => _page.Locator("[data-test=continue]");
    public ILocator Error => _page.Locator("[data-test=error]");

    // Step 2: overview
    private ILocator ItemPrices => _page.Locator("[data-test=inventory-item-price]");
    private ILocator SubtotalLabel => _page.Locator("[data-test=subtotal-label]");
    private ILocator FinishButton => _page.Locator("[data-test=finish]");

    // Step 3: complete
    public ILocator CompleteHeader => _page.Locator("[data-test=complete-header]");

    public async Task OpenCartAsync() => await CartLink.ClickAsync();

    public async Task StartCheckoutAsync() => await CheckoutButton.ClickAsync();

    public async Task EnterDetailsAsync(string first, string last, string postcode)
    {
        await FirstName.FillAsync(first);
        await LastName.FillAsync(last);
        await PostalCode.FillAsync(postcode);
        await ContinueButton.ClickAsync();
    }

    public async Task FinishAsync() => await FinishButton.ClickAsync();

    // Sum of item prices shown on the overview, e.g. "$29.99" -> 29.99
    public async Task<decimal> SumOfItemPricesAsync()
    {
        var texts = await ItemPrices.AllInnerTextsAsync();
        return texts.Sum(t => decimal.Parse(t.TrimStart('$'), System.Globalization.CultureInfo.InvariantCulture));
    }

    // "Item total: $39.98" -> 39.98
    public async Task<decimal> SubtotalAsync()
    {
        var text = await SubtotalLabel.InnerTextAsync();
        return decimal.Parse(text.Split('$')[1], System.Globalization.CultureInfo.InvariantCulture);
    }
}
