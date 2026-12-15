using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;
using NUnit.Framework;
using NUnit.Framework.Interfaces;

namespace QeShowcase.Support;

// Every UI test inherits this. It records a Playwright trace (screenshots, DOM, network,
// console) and keeps it only when the test fails, so failures arrive with evidence.
public class BaseTest : PageTest
{
    public override BrowserNewContextOptions ContextOptions() => new() { BaseURL = TestEnv.BaseUrl };

    [SetUp]
    public async Task StartTrace() =>
        await Context.Tracing.StartAsync(new() { Screenshots = true, Snapshots = true, Sources = true });

    [TearDown]
    public async Task SaveTraceOnFailure()
    {
        var failed = TestContext.CurrentContext.Result.Outcome.Status == TestStatus.Failed;
        var path = failed
            ? Path.Combine(TestContext.CurrentContext.WorkDirectory, "traces",
                $"{TestEnv.Name}-{TestContext.CurrentContext.Test.Name}.zip".Replace('/', '_'))
            : null;
        await Context.Tracing.StopAsync(new() { Path = path });
        if (path != null) TestContext.AddTestAttachment(path, "Playwright trace");
    }
}
