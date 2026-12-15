using Microsoft.Playwright.NUnit;
using NUnit.Framework;
using QeShowcase.Pages;
using QeShowcase.Support;

namespace QeShowcase.Tests;

[Parallelizable(ParallelScope.Self)]
[TestFixture]
public class LoginTests : BaseTest
{
    // saucedemo.com publishes these demo accounts on its login page.
    private const string Password = "secret_sauce";

    [Test, Category("smoke")]
    public async Task ValidUser_SeesProducts()
    {
        var login = new LoginPage(Page);
        await login.GotoAsync();
        await login.LoginAsync("standard_user", Password);

        var inventory = new InventoryPage(Page);
        await Expect(inventory.Title).ToHaveTextAsync("Products");
    }

    // Data-driven test: same steps, several inputs (like JUnit's @ParameterizedTest).
    [TestCase("locked_out_user", "Sorry, this user has been locked out")]
    [TestCase("standard_user", "Username and password do not match", "wrong")]
    [Category("regression")]
    public async Task InvalidLogin_ShowsError(string user, string expected, string password = Password)
    {
        var login = new LoginPage(Page);
        await login.GotoAsync();
        await login.LoginAsync(user, password);

        await Expect(login.Error).ToContainTextAsync(expected);
    }
}
