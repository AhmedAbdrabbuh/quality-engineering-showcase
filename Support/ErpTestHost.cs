using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using NUnit.Framework;
using Testcontainers.PostgreSql;

namespace QeShowcase.Support;

// Starts a throwaway PostgreSQL in Docker (Testcontainers) and hosts MiniErp in memory against it.
// Every test class gets a clean database; nothing is shared with other runs or environments.
public sealed class ErpTestHost : IAsyncDisposable
{
    private PostgreSqlContainer? _db;
    private WebApplicationFactory<Program>? _factory;

    public string ConnectionString => _db!.GetConnectionString();

    public async Task StartAsync(IDictionary<string, string>? settings = null)
    {
        try
        {
            _db = new PostgreSqlBuilder("postgres:17-alpine").Build();
            await _db.StartAsync();
        }
        catch (Exception e)
        {
            Assert.Ignore($"Docker is not running, so database tests were skipped ({e.GetType().Name}).");
        }
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:Erp", _db!.GetConnectionString());
            foreach (var (k, v) in settings ?? new Dictionary<string, string>()) b.UseSetting(k, v);
        });

        // Wait for readiness (database + schema), exactly as Kubernetes does, before any test runs.
        var probe = _factory.CreateClient();
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while ((await probe.GetAsync("/health/ready")).StatusCode != System.Net.HttpStatusCode.OK)
        {
            if (DateTime.UtcNow > deadline) Assert.Fail("MiniErp did not become ready within 30s");
            await Task.Delay(250);
        }
    }

    public HttpClient ClientFor(string? tenant)
    {
        var client = _factory!.CreateClient();
        if (tenant != null) client.DefaultRequestHeaders.Add("X-Tenant", tenant);
        return client;
    }

    public async ValueTask DisposeAsync()
    {
        if (_factory != null) await _factory.DisposeAsync();
        if (_db != null) await _db.DisposeAsync();
    }
}
