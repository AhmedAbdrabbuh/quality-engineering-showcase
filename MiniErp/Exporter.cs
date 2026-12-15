using System.Text.Json;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.SQS;
using Amazon.SQS.Model;

namespace MiniErp;

// Exports an invoice to S3 and announces it on SQS, for downstream systems (e.g. a payments service).
// Locally and in tests this talks to LocalStack, so no AWS account or bill is needed.
public class InvoiceExporter
{
    private readonly IAmazonS3? _s3;
    private readonly IAmazonSQS? _sqs;
    private readonly string _bucket;
    private readonly string _queue;

    public bool Enabled => _s3 != null && _sqs != null;

    public InvoiceExporter(IConfiguration config)
    {
        _bucket = config["Export:Bucket"] ?? "invoice-exports";
        _queue = config["Export:Queue"] ?? "invoice-events";
        var url = config["AWS:ServiceURL"];
        if (string.IsNullOrWhiteSpace(url)) return;   // export switched off
        var creds = new BasicAWSCredentials("test", "test");   // LocalStack accepts any credentials
        _s3 = new AmazonS3Client(creds, new AmazonS3Config
            { ServiceURL = url, ForcePathStyle = true, AuthenticationRegion = "ap-southeast-2" });
        _sqs = new AmazonSQSClient(creds, new AmazonSQSConfig
            { ServiceURL = url, AuthenticationRegion = "ap-southeast-2" });
    }

    public async Task<string> ExportAsync(string tenant, InvoiceDto invoice)
    {
        var key = $"{tenant}/invoice-{invoice.Id}.json";   // tenant prefix keeps tenants apart
        await _s3!.PutObjectAsync(new PutObjectRequest
        {
            BucketName = _bucket, Key = key, ContentType = "application/json",
            ContentBody = JsonSerializer.Serialize(invoice, JsonSerializerOptions.Web)
        });
        var queueUrl = (await _sqs!.GetQueueUrlAsync(_queue)).QueueUrl;
        await _sqs.SendMessageAsync(new SendMessageRequest
        {
            QueueUrl = queueUrl,
            MessageBody = JsonSerializer.Serialize(new { type = "InvoiceExported", tenant, invoiceId = invoice.Id, total = invoice.Total, key },
                JsonSerializerOptions.Web)
        });
        return key;
    }
}
