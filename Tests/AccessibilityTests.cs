using Deque.AxeCore.Playwright;
using NUnit.Framework;
using QeShowcase.Pages;
using QeShowcase.Support;

namespace QeShowcase.Tests;

// WCAG checks with axe-core. Critical issues fail the build; the rest are reported as warnings
// so the team sees them without blocking every release.
[TestFixture]
public class AccessibilityTests : BaseTest
{
    [Test, Category("regression"), Category("a11y")]
    public async Task LoginPage_HasNoCriticalWcagIssues()
    {
        var login = new LoginPage(Page);
        await login.GotoAsync();

        var results = await Page.RunAxe();
        foreach (var v in results.Violations)
            TestContext.Progress.WriteLine($"[a11y] {v.Impact}: {v.Id} ({v.Nodes.Length} nodes) {v.HelpUrl}");

        var critical = results.Violations.Where(v => v.Impact == "critical").ToList();
        if (results.Violations.Length > critical.Count)
            Assert.Warn($"{results.Violations.Length - critical.Count} non-critical accessibility issues, see output");
        Assert.That(critical, Is.Empty, "Critical WCAG violations found");
    }
}
