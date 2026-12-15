using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Npgsql;
using NUnit.Framework;
using QeShowcase.Support;

namespace QeShowcase.Tests;

// Tests against our own multi-tenant system with a real database (Testcontainers).
[TestFixture, Category("docker"), Category("erp")]
public class ErpApiTests
{
    private readonly ErpTestHost _host = new();
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [OneTimeSetUp] public Task Start() => _host.StartAsync();
    [OneTimeTearDown] public async Task Stop() => await _host.DisposeAsync();

    private static object Invoice(string customer, params (string d, int q, decimal p)[] lines) =>
        new { customer, lines = lines.Select(l => new { description = l.d, quantity = l.q, unitPrice = l.p }) };

    private async Task<JsonElement> CreateAsync(string tenant, object body)
    {
        var res = await _host.ClientFor(tenant).PostAsJsonAsync("/api/invoices", body);
        Assert.That(res.StatusCode, Is.EqualTo(HttpStatusCode.Created), await res.Content.ReadAsStringAsync());
        return await res.Content.ReadFromJsonAsync<JsonElement>(Json);
    }

    // Business rule: lines rounded half away from zero, then 10% GST on the subtotal.
    [Test, Category("regression")]
    public async Task CreateInvoice_CalculatesGstAndTotalWithCorrectRounding()
    {
        var inv = await CreateAsync("acme", Invoice("Brisbane City Council",
            ("Licence", 2, 19.99m), ("Rounding edge", 1, 5.005m)));

        Assert.Multiple(() =>
        {
            Assert.That(inv.GetProperty("subtotal").GetDecimal(), Is.EqualTo(44.99m)); // 39.98 + 5.01 (not 5.00)
            Assert.That(inv.GetProperty("gst").GetDecimal(), Is.EqualTo(4.50m));       // 4.499 -> 4.50
            Assert.That(inv.GetProperty("total").GetDecimal(), Is.EqualTo(49.49m));
        });
    }

    // Multi-tenancy: one tenant must never see another tenant's data.
    [Test, Category("regression"), Category("security")]
    public async Task TenantIsolation_OtherTenantCannotSeeInvoice()
    {
        var inv = await CreateAsync("acme", Invoice("Acme only", ("Item", 1, 10m)));
        var id = inv.GetProperty("id").GetInt32();

        var other = _host.ClientFor("globex");
        var direct = await other.GetAsync($"/api/invoices/{id}");
        var list = await other.GetFromJsonAsync<JsonElement>("/api/invoices", Json);

        Assert.That(direct.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "404, not 403: don't reveal it exists");
        Assert.That(list.EnumerateArray().Any(i => i.GetProperty("id").GetInt32() == id), Is.False);
    }

    [Test, Category("security")]
    public async Task MissingTenantHeader_Returns401()
    {
        var res = await _host.ClientFor(null).GetAsync("/api/invoices");
        Assert.That(res.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [TestCase("", 1, 10.0, TestName = "Invalid_EmptyCustomer")]
    [TestCase("Valid customer", 0, 10.0, TestName = "Invalid_ZeroQuantity")]
    [TestCase("Valid customer", 1, -1.0, TestName = "Invalid_NegativePrice")]
    [Category("regression")]
    public async Task InvalidInvoice_Returns400(string customer, int qty, double price)
    {
        var res = await _host.ClientFor("acme").PostAsJsonAsync("/api/invoices",
            Invoice(customer, ("Item", qty, (decimal)price)));
        Assert.That(res.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    // Injection attempt is stored as plain data and the table still works.
    [Test, Category("security")]
    public async Task SqlInjectionText_IsStoredAsData()
    {
        const string evil = "Robert'); DROP TABLE \"Invoices\";--";
        var inv = await CreateAsync("acme", Invoice(evil, ("Item", 1, 1m)));
        var again = await _host.ClientFor("acme").GetFromJsonAsync<JsonElement>(
            $"/api/invoices/{inv.GetProperty("id").GetInt32()}", Json);
        Assert.That(again.GetProperty("customer").GetString(), Is.EqualTo(evil));
    }

    [Test, Category("security")]
    public async Task SecurityHeaders_ArePresent()
    {
        var res = await _host.ClientFor("acme").GetAsync("/api/invoices");
        foreach (var h in new[] { "X-Content-Type-Options", "X-Frame-Options", "Content-Security-Policy",
                     "Permissions-Policy", "Cross-Origin-Opener-Policy", "Cross-Origin-Embedder-Policy",
                     "Cross-Origin-Resource-Policy" })
            Assert.That(res.Headers.Contains(h), Is.True, $"Missing header {h}");

        // From the ZAP finding: these CSP directives don't inherit default-src.
        var csp = string.Join(";", res.Headers.GetValues("Content-Security-Policy"));
        foreach (var directive in new[] { "frame-ancestors 'none'", "form-action 'self'", "base-uri 'self'" })
            Assert.That(csp, Does.Contain(directive));

        // Tenant data must not be cached by shared proxies.
        Assert.That(res.Headers.CacheControl?.NoStore, Is.True, "API responses need Cache-Control: no-store");
    }

    // Verify at database level, not just through the API.
    [Test, Category("regression")]
    public async Task CreatedInvoice_IsPersistedWithTenantInDatabase()
    {
        var tenant = $"run-{Guid.NewGuid():N}"[..12];   // unique per run: no clashes
        await CreateAsync(tenant, Invoice("Db check", ("Item", 3, 2m)));

        await using var conn = new NpgsqlConnection(_host.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(
            "SELECT \"Total\" FROM \"Invoices\" WHERE \"Tenant\" = @t", conn);
        cmd.Parameters.AddWithValue("t", tenant);
        var total = (decimal?)await cmd.ExecuteScalarAsync();

        Assert.That(total, Is.EqualTo(6.60m));   // 6.00 + 10% GST
    }

    // Regression test for the load-test finding: list must be paged and bounded.
    [Test, Category("regression"), Category("performance")]
    public async Task List_IsPaged_WithTotalCountHeader()
    {
        var tenant = $"page-{Guid.NewGuid():N}"[..13];
        var client = _host.ClientFor(tenant);
        for (var i = 0; i < 60; i++)
            await client.PostAsJsonAsync("/api/invoices", Invoice($"Customer {i}", ("Item", 1, 1m)));

        var first = await client.GetAsync("/api/invoices");               // default page size 50
        var second = await client.GetAsync("/api/invoices?page=2");
        var page1 = await first.Content.ReadFromJsonAsync<JsonElement>(Json);
        var page2 = await second.Content.ReadFromJsonAsync<JsonElement>(Json);

        Assert.Multiple(() =>
        {
            Assert.That(page1.GetArrayLength(), Is.EqualTo(50));
            Assert.That(page2.GetArrayLength(), Is.EqualTo(10));
            Assert.That(first.Headers.GetValues("X-Total-Count").Single(), Is.EqualTo("60"));
        });
    }

    [TestCase("pageSize=500", TestName = "Paging_PageSizeTooBig_Returns400")]
    [TestCase("page=0", TestName = "Paging_PageZero_Returns400")]
    [Category("regression")]
    public async Task Paging_InvalidValues_Return400(string query)
    {
        var res = await _host.ClientFor("acme").GetAsync($"/api/invoices?{query}");
        Assert.That(res.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }
}
