using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using NUnit.Framework;

namespace QeShowcase.Tests;

// Regression tests for the chaos-test finding: database outage must give a fast, clean 503, never a 500.
// No Docker needed: the API is pointed at a port where no database is listening.
[TestFixture, Category("resilience"), Category("regression")]
public class ResilienceTests
{
    private WebApplicationFactory<Program> _factory = null!;

    [OneTimeSetUp]
    public void Start() => _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        b.UseSetting("ConnectionStrings:Erp", "Host=127.0.0.1;Port=1;Database=erp;Username=x;Password=x;Timeout=1"));

    [OneTimeTearDown]
    public void Stop() => _factory.Dispose();

    [Test]
    public void App_StartsEvenWhenDatabaseIsDown() =>
        Assert.That(async () => await _factory.CreateClient().GetAsync("/health"), Throws.Nothing);

    // From the Kubernetes deploy finding: readiness must say NOT ready while the database is down.
    [Test]
    public async Task Readiness_IsNotReady_WhenDatabaseIsDown()
    {
        var res = await _factory.CreateClient().GetAsync("/health/ready");
        Assert.That(res.StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
    }

    [TestCase("GET", "/api/invoices")]
    [TestCase("GET", "/api/invoices/1")]
    [TestCase("POST", "/api/invoices")]
    public async Task DatabaseDown_Returns503WithRetryAfter_Quickly(string method, string path)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Tenant", "acme");
        var req = new HttpRequestMessage(new HttpMethod(method), path);
        if (method == "POST")
            req.Content = JsonContent.Create(new { customer = "x", lines = new[] { new { description = "x", quantity = 1, unitPrice = 1m } } });

        var sw = Stopwatch.StartNew();
        var res = await client.SendAsync(req);
        sw.Stop();

        Assert.Multiple(() =>
        {
            Assert.That(res.StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable), "outage must be a clean 503, never a 500");
            Assert.That(res.Headers.Contains("Retry-After"), Is.True);
            Assert.That(sw.Elapsed, Is.LessThan(TimeSpan.FromSeconds(3)), "fail fast, don't make users wait");
        });
    }
}
