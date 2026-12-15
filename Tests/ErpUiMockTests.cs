using Microsoft.Playwright;
using NUnit.Framework;
using QeShowcase.Support;

namespace QeShowcase.Tests;

// Network mocking: force the states a real backend rarely produces (errors, slowness, empty data).
[TestFixture, Category("regression"), Category("mocking")]
public class ErpUiMockTests : BaseTest
{
    private ILocator Status => Page.Locator("[data-test=status]");
    private ILocator Rows => Page.Locator("[data-test=invoice-row]");

    [SetUp] public Task Serve() => ErpPage.ServeUiAsync(Page);

    [Test, Category("smoke")]
    public async Task ShowsInvoicesFromApi_AndSendsTenantHeader()
    {
        string? tenantSent = null;
        await Page.RouteAsync("**/api/invoices", async r =>
        {
            tenantSent = r.Request.Headers.GetValueOrDefault("x-tenant");
            await r.FulfillAsync(new() { ContentType = "application/json", Path = ErpPage.MockFile("invoices.json") });
        });

        await Page.GotoAsync(ErpPage.Url);

        await Expect(Rows).ToHaveCountAsync(2);
        await Expect(Rows.First).ToContainTextAsync("Brisbane City Council");
        await Expect(Rows.First).ToContainTextAsync("$49.49");
        Assert.That(tenantSent, Is.EqualTo("acme"), "UI must send the tenant header");
    }

    [Test]
    public async Task ApiReturns500_ShowsFriendlyError()
    {
        await Page.RouteAsync("**/api/invoices", r => r.FulfillAsync(new() { Status = 500, Body = "boom" }));
        await Page.GotoAsync(ErpPage.Url);
        await Expect(Status).ToHaveTextAsync("Could not load invoices. Please try again.");
        await Expect(Page.Locator("[data-test=invoice-table]")).ToBeHiddenAsync();
    }

    [Test]
    public async Task EmptyList_ShowsEmptyState()
    {
        await Page.RouteAsync("**/api/invoices", r => r.FulfillAsync(new() { ContentType = "application/json", Body = "[]" }));
        await Page.GotoAsync(ErpPage.Url);
        await Expect(Status).ToHaveTextAsync("No invoices yet.");
    }

    [Test]
    public async Task SlowApi_ShowsLoadingThenData()
    {
        await Page.RouteAsync("**/api/invoices", async r =>
        {
            await Task.Delay(2000);   // simulate a slow backend
            await r.FulfillAsync(new() { ContentType = "application/json", Path = ErpPage.MockFile("invoices.json") });
        });

        await Page.GotoAsync(ErpPage.Url);
        await Expect(Status).ToHaveTextAsync("Loading invoices…");
        await Expect(Rows).ToHaveCountAsync(2, new() { Timeout = 5000 });
    }

    [Test, Category("security")]
    public async Task ScriptInCustomerName_IsShownAsTextNotRun()
    {
        var dialogFired = false;
        Page.Dialog += (_, d) => { dialogFired = true; d.DismissAsync(); };
        await Page.RouteAsync("**/api/invoices", r => r.FulfillAsync(new()
        {
            ContentType = "application/json",
            Body = """[{"id":9,"customer":"<img src=x onerror=alert(1)>","subtotal":1,"gst":0.1,"total":1.1,"lines":[]}]"""
        }));

        await Page.GotoAsync(ErpPage.Url);
        await Expect(Rows.First).ToContainTextAsync("<img src=x onerror=alert(1)>");
        Assert.That(dialogFired, Is.False, "XSS: injected script ran");
    }
}
