using System.Text.Json;
using Microsoft.Playwright.NUnit;
using NUnit.Framework;
using QeShowcase.Pages;
using QeShowcase.Support;

namespace QeShowcase.Tests;

public record UserCase(string User, bool ShouldLogin)
{
    public override string ToString() => $"{User}/{(ShouldLogin ? "ok" : "fail")}";
}

[Parallelizable(ParallelScope.Self)]
[TestFixture]
public class EnvDataTests : BaseTest
{
    // Reads TestData/<env>/users.json, so dev and staging run different cases.
    public static IEnumerable<UserCase> Users() =>
        JsonSerializer.Deserialize<List<UserCase>>(File.ReadAllText(TestEnv.DataPath("users.json")))!;

    [TestCaseSource(nameof(Users)), Category("regression")]
    public async Task Login_UsesEnvironmentData(UserCase c)
    {
        TestContext.Progress.WriteLine($"[{TestEnv.Name}] run {TestEnv.RunId}: {c}");

        var login = new LoginPage(Page);
        await login.GotoAsync();
        await login.LoginAsync(c.User, TestEnv.Password);

        if (c.ShouldLogin)
            await Expect(Page.Locator("[data-test=title]")).ToHaveTextAsync("Products");
        else
            await Expect(login.Error).ToBeVisibleAsync();
    }
}
