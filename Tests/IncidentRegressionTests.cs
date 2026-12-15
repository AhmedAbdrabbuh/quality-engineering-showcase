using NUnit.Framework;
using QeShowcase.Pages;
using QeShowcase.Support;

namespace QeShowcase.Tests;

// Pattern for turning production incidents and post-incident review (PIR) findings into
// permanent coverage. Each test names the incident it guards against. See docs/PLAYBOOK.md.
[TestFixture]
public class IncidentRegressionTests : BaseTest
{
    // Example incident (made up for practice):
    // INC-1042: cart badge kept its count after logout, so the next user saw a stale cart.
    [Test, Category("regression"), Category("incident")]
    [Property("Incident", "INC-1042")]
    public async Task INC1042_CartIsEmptyForNextUserAfterLogout()
    {
        var login = new LoginPage(Page);
        await login.GotoAsync();
        await login.LoginAsync("standard_user", TestEnv.Password);

        var inventory = new InventoryPage(Page);
        await inventory.AddToCartAsync("sauce-labs-backpack");
        await Expect(inventory.CartBadge).ToHaveTextAsync("1");

        await Page.Locator("#react-burger-menu-btn").ClickAsync();
        await Page.Locator("[data-test=logout-sidebar-link]").ClickAsync();
        await Context.ClearCookiesAsync();
        await Page.EvaluateAsync("() => localStorage.clear()");

        await login.LoginAsync("standard_user", TestEnv.Password);
        await Expect(inventory.CartBadge).ToHaveCountAsync(0);
    }
}
