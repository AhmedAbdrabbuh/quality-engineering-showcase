using NUnit.Framework;
using QeShowcase.Pages;
using QeShowcase.Support;

namespace QeShowcase.Tests;

// AI-assisted test: drafted by an AI assistant (Claude) from the plain-English spec below,
// then reviewed and hardened by a person using the checklist in docs/AI_TESTING.md.
//
// Spec: "As a shopper, when I sort products Z to A, the names are in reverse alphabetical order,
//        and the sort choice does not change what is in my cart."
//
// What the review changed from the first draft:
//  1. Draft compared against a hard-coded list of 6 names: replaced with a computed expected order,
//     so the test survives new products.
//  2. Draft used Thread.Sleep(1000) after sorting: replaced with a web-first assertion.
//  3. Draft only checked the first name: now checks the whole order.
//  4. Draft ignored the second half of the spec (cart unaffected): added.
//  5. Draft used CSS classes for selectors: switched to data-test attributes.
[TestFixture, Category("regression"), Category("ai-assisted")]
public class AiAssistedTests : BaseTest
{
    [Test]
    public async Task SortZtoA_ReversesNames_AndKeepsCart()
    {
        var login = new LoginPage(Page);
        await login.GotoAsync();
        await login.LoginAsync("standard_user", TestEnv.Password);

        var inventory = new InventoryPage(Page);
        await inventory.AddToCartAsync("sauce-labs-backpack");
        await inventory.SortAsync("za");

        var names = Page.Locator("[data-test=inventory-item-name]");
        await Expect(names.First).Not.ToHaveTextAsync("Sauce Labs Backpack");   // wait for re-render
        var actual = await names.AllInnerTextsAsync();
        var expected = actual.OrderByDescending(n => n, StringComparer.Ordinal).ToList();

        Assert.That(actual, Is.EqualTo(expected), "Names should be in Z to A order");
        await Expect(inventory.CartBadge).ToHaveTextAsync("1");
    }
}
