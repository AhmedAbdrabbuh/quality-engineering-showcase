using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.SQS;
using Amazon.SQS.Model;
using NUnit.Framework;
using QeShowcase.Support;
using Testcontainers.LocalStack;

namespace QeShowcase.Tests;

// AWS integration tested locally: LocalStack provides S3 and SQS in Docker. No AWS account, no bill.
[TestFixture, Category("docker"), Category("aws")]
public class AwsExportTests
{
    private const string Bucket = "invoice-exports";
    private const string Queue = "invoice-events";
    private LocalStackContainer? _aws;
    private readonly ErpTestHost _host = new();
    private AmazonS3Client _s3 = null!;
    private AmazonSQSClient _sqs = null!;
    private string _queueUrl = "";

    [OneTimeSetUp]
    public async Task Start()
    {
        try
        {
            _aws = new LocalStackBuilder("localstack/localstack:3.8").Build();
            await _aws.StartAsync();
        }
        catch (Exception e) { Assert.Ignore($"Docker is not running ({e.GetType().Name})."); }

        var url = _aws!.GetConnectionString();
        var creds = new BasicAWSCredentials("test", "test");
        _s3 = new AmazonS3Client(creds, new AmazonS3Config { ServiceURL = url, ForcePathStyle = true, AuthenticationRegion = "ap-southeast-2" });
        _sqs = new AmazonSQSClient(creds, new AmazonSQSConfig { ServiceURL = url, AuthenticationRegion = "ap-southeast-2" });
        // Outside us-east-1, S3 requires the bucket's region (location constraint). Same rule as real AWS.
        await _s3.PutBucketAsync(new Amazon.S3.Model.PutBucketRequest { BucketName = Bucket, BucketRegionName = "ap-southeast-2" });
        _queueUrl = (await _sqs.CreateQueueAsync(Queue)).QueueUrl;

        await _host.StartAsync(new Dictionary<string, string> { ["AWS:ServiceURL"] = url });
    }

    [OneTimeTearDown]
    public async Task Stop()
    {
        await _host.DisposeAsync();
        if (_aws != null) await _aws.DisposeAsync();
    }

    private async Task<int> CreateInvoice(string tenant)
    {
        var res = await _host.ClientFor(tenant).PostAsJsonAsync("/api/invoices",
            new { customer = "Export check", lines = new[] { new { description = "Licence", quantity = 2, unitPrice = 19.99m } } });
        return (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    [Test, Category("regression")]
    public async Task Export_WritesInvoiceToS3_UnderTenantPrefix_AndPublishesEvent()
    {
        var id = await CreateInvoice("acme");

        var res = await _host.ClientFor("acme").PostAsync($"/api/invoices/{id}/export", null);
        Assert.That(res.StatusCode, Is.EqualTo(HttpStatusCode.Accepted));

        // S3: object exists under the tenant's prefix, with the right total
        var obj = await _s3.GetObjectAsync(Bucket, $"acme/invoice-{id}.json");
        using var reader = new StreamReader(obj.ResponseStream);
        var stored = JsonDocument.Parse(await reader.ReadToEndAsync()).RootElement;
        Assert.That(stored.GetProperty("total").GetDecimal(), Is.EqualTo(43.98m));   // 39.98 + 4.00 GST

        // SQS: an InvoiceExported event for this invoice
        var msgs = await _sqs.ReceiveMessageAsync(new ReceiveMessageRequest
            { QueueUrl = _queueUrl, MaxNumberOfMessages = 10, WaitTimeSeconds = 5 });
        var evt = msgs.Messages.Select(m => JsonDocument.Parse(m.Body).RootElement)
            .FirstOrDefault(e => e.GetProperty("invoiceId").GetInt32() == id);
        Assert.That(evt.ValueKind, Is.EqualTo(JsonValueKind.Object), "No InvoiceExported event on the queue");
        Assert.Multiple(() =>
        {
            Assert.That(evt.GetProperty("type").GetString(), Is.EqualTo("InvoiceExported"));
            Assert.That(evt.GetProperty("tenant").GetString(), Is.EqualTo("acme"));
        });
    }

    [Test, Category("security")]
    public async Task Export_OtherTenantsInvoice_Returns404_AndWritesNothing()
    {
        var id = await CreateInvoice("acme");

        var res = await _host.ClientFor("globex").PostAsync($"/api/invoices/{id}/export", null);
        Assert.That(res.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));

        var list = await _s3.ListObjectsV2Async(new() { BucketName = Bucket, Prefix = "globex/" });
        Assert.That(list.S3Objects ?? [], Is.Empty, "Nothing should be written for the other tenant");
    }
}
