using System.Net.Http.Json;
using System.Text.Json;
using NUnit.Framework;
using QeShowcase.Support;

namespace QeShowcase.Tests;

[TestFixture, Category("contract")]
public class ContractTests
{
    private static readonly Dictionary<string, string> InvoiceContract = Contract.Load("invoice.contract.json");

    // Consumer side: the mock data our UI tests rely on must match the contract.
    [Test, Category("smoke")]
    public void UiMocks_MatchInvoiceContract()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(ErpPage.MockFile("invoices.json")));
        var problems = doc.RootElement.EnumerateArray()
            .SelectMany((item, i) => Contract.Violations(item, InvoiceContract).Select(p => $"mock[{i}]: {p}")).ToList();
        Assert.That(problems, Is.Empty);
    }

    // Provider side: the real API must honour the same contract.
    [Test, Category("docker")]
    public async Task RealApi_HonoursInvoiceContract()
    {
        await using var host = new ErpTestHost();
        await host.StartAsync();
        var client = host.ClientFor("contract");
        await client.PostAsJsonAsync("/api/invoices",
            new { customer = "Contract check", lines = new[] { new { description = "x", quantity = 1, unitPrice = 1m } } });

        var list = await client.GetFromJsonAsync<JsonElement>("/api/invoices");
        Assert.That(list.GetArrayLength(), Is.GreaterThan(0));
        var problems = list.EnumerateArray().SelectMany(i => Contract.Violations(i, InvoiceContract)).ToList();
        Assert.That(problems, Is.Empty, string.Join("; ", problems));
    }
}
