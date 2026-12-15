using Microsoft.Playwright.NUnit;
using NUnit.Framework;
using QeShowcase.Pages;
using QeShowcase.Support;

namespace QeShowcase.Tests;

[Parallelizable(ParallelScope.Self)]
[TestFixture]
public class InventoryTests : BaseTest
{
    private InventoryPage _inventory = null!;

    // Runs before every test, like JUnit's @BeforeEach or Cypress beforeEach.
    [SetUp]
    public async Task LogIn()
    {
        var login = new LoginPage(Page);
        await login.GotoAsync();
        await login.LoginAsync("standard_user", "secret_sauce");
        _inventory = new InventoryPage(Page);
    }

    [Test, Category("smoke")]
    public async Task AddTwoItems_CartShowsTwo()
    {
        await _inventory.AddToCartAsync("sauce-labs-backpack");
        await _inventory.AddToCartAsync("sauce-labs-bike-light");

        await Expect(_inventory.CartBadge).ToHaveTextAsync("2");
    }

    [Test, Category("regression")]
    public async Task SortLowToHigh_PricesAscend()
    {
        await _inventory.SortAsync("lohi");
        var prices = await _inventory.GetPricesAsync();

        Assert.That(prices, Is.Ordered.Ascending);
    }

    [Test, Category("smoke")]
    public async Task Checkout_CompletesOrder()
    {
        await _inventory.AddToCartAsync("sauce-labs-backpack");

        var checkout = new CheckoutPage(Page);
        await checkout.OpenCartAsync();
        await Expect(checkout.CartItems).ToHaveCountAsync(1);

        await checkout.StartCheckoutAsync();
        await checkout.EnterDetailsAsync("Ahmed", "Test", "4110");
        await checkout.FinishAsync();

        await Expect(checkout.CompleteHeader).ToHaveTextAsync("Thank you for your order!");
    }

    [Test, Category("regression")]
    public async Task Checkout_SubtotalMatchesItemPrices()
    {
        await _inventory.AddToCartAsync("sauce-labs-backpack");
        await _inventory.AddToCartAsync("sauce-labs-bike-light");

        var checkout = new CheckoutPage(Page);
        await checkout.OpenCartAsync();
        await checkout.StartCheckoutAsync();
        await checkout.EnterDetailsAsync("Ahmed", "Test", "4110");

        // Business rule check, not just a page check: the total must equal the items.
        Assert.That(await checkout.SubtotalAsync(), Is.EqualTo(await checkout.SumOfItemPricesAsync()));
    }

    // Each row: which field is left empty, and the error the user should see.
    [TestCase("", "Test", "4110", "First Name is required")]
    [TestCase("Ahmed", "", "4110", "Last Name is required")]
    [TestCase("Ahmed", "Test", "", "Postal Code is required")]
    [Category("regression")]
    public async Task Checkout_MissingDetails_ShowsError(string first, string last, string postcode, string expected)
    {
        await _inventory.AddToCartAsync("sauce-labs-backpack");

        var checkout = new CheckoutPage(Page);
        await checkout.OpenCartAsync();
        await checkout.StartCheckoutAsync();
        await checkout.EnterDetailsAsync(first, last, postcode);

        await Expect(checkout.Error).ToContainTextAsync(expected);
    }
}
