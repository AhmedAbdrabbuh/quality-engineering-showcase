using System.Text.Json;
using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;
using NUnit.Framework;

namespace QeShowcase.Tests;

// API-level assurance: faster and cheaper than UI, so checks are pushed down here where possible.
// Uses JSONPlaceholder, a stable public fake REST API (the k6 test API now returns HTML).
[TestFixture]
public class ApiTests : PlaywrightTest
{
    private IAPIRequestContext _api = null!;

    [SetUp]
    public async Task CreateClient() =>
        _api = await Playwright.APIRequest.NewContextAsync(new() { BaseURL = "https://jsonplaceholder.typicode.com" });

    [TearDown]
    public async Task Dispose() => await _api.DisposeAsync();

    [Test, Category("smoke"), Category("api")]
    public async Task Posts_ReturnsListWithinBudget()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var res = await _api.GetAsync("/posts");
        sw.Stop();

        Assert.That(res.Status, Is.EqualTo(200));
        Assert.That(res.Headers["content-type"], Does.Contain("application/json"), "Expected JSON, got something else");
        using var doc = JsonDocument.Parse(await res.TextAsync());
        Assert.That(doc.RootElement.ValueKind, Is.EqualTo(JsonValueKind.Array));
        Assert.That(doc.RootElement.GetArrayLength(), Is.GreaterThan(0));
        // Functional pass is not enough: a simple response-time budget catches "slow but working".
        Assert.That(sw.ElapsedMilliseconds, Is.LessThan(2000), "Response slower than 2s budget");
    }

    [Test, Category("regression"), Category("api")]
    public async Task Post_HasExpectedContract()
    {
        var res = await _api.GetAsync("/posts/1");
        Assert.That(res.Ok, Is.True);
        using var doc = JsonDocument.Parse(await res.TextAsync());
        foreach (var field in new[] { "userId", "id", "title", "body" })
            Assert.That(doc.RootElement.TryGetProperty(field, out _), Is.True, $"Missing field: {field}");
    }

    [Test, Category("regression"), Category("api")]
    public async Task UnknownPost_Returns404()
    {
        var res = await _api.GetAsync("/posts/999999");
        Assert.That(res.Status, Is.EqualTo(404));
    }
}
