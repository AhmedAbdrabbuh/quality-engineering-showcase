using Microsoft.Playwright;

namespace QeShowcase.Pages;

// Page object: wraps the login screen so tests read like user steps.
public class LoginPage
{
    private readonly IPage _page;

    public LoginPage(IPage page) => _page = page;

    // Properties with expression bodies: C#'s short form of a getter.
    private ILocator Username => _page.Locator("[data-test=username]");
    private ILocator Password => _page.Locator("[data-test=password]");
    private ILocator LoginButton => _page.Locator("[data-test=login-button]");
    public ILocator Error => _page.Locator("[data-test=error]");

    public async Task GotoAsync() => await _page.GotoAsync(QeShowcase.Support.TestEnv.BaseUrl);

    public async Task LoginAsync(string user, string password)
    {
        await Username.FillAsync(user);
        await Password.FillAsync(password);
        await LoginButton.ClickAsync();
    }
}
