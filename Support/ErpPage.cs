using System.Text.RegularExpressions;
using Microsoft.Playwright;
using NUnit.Framework;

namespace QeShowcase.Support;

// Serves the real MiniErp UI files with no server, and lets each test decide what the API returns.
// Hermetic: no network, no database, same result on every machine.
public static class ErpPage
{
    public const string Url = "http://erp.test/?tenant=acme";

    private static string Web(string file) => Path.GetFullPath(Path.Combine(
        TestContext.CurrentContext.TestDirectory, "..", "..", "..", "MiniErp", "wwwroot", file));

    public static string MockFile(string file) =>
        Path.Combine(AppContext.BaseDirectory, "TestData", "mocks", file);

    public static async Task ServeUiAsync(IPage page)
    {
        // The page itself, with or without a query string (?tenant=...)
        await page.RouteAsync(new Regex(@"^http://erp\.test/(\?.*)?$"), r => r.FulfillAsync(new()
            { ContentType = "text/html", Body = File.ReadAllText(Web("index.html")) }));
        await page.RouteAsync("http://erp.test/app.js", r => r.FulfillAsync(new()
            { ContentType = "application/javascript", Body = File.ReadAllText(Web("app.js")) }));
    }
}
