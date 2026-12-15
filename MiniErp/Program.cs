using Microsoft.EntityFrameworkCore;
using MiniErp;
using Npgsql;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateBuilder(args);

// Connection string resolved at runtime, so tests (Testcontainers) can override it.
// Resilience: one quick retry on transient database errors, then fail fast.
// Chaos run 1 (15 Dec 2026): 3 retries up to 1s each made a DB outage slower for users (p95 2.01s).
builder.Services.AddDbContext<ErpDb>((sp, o) => o.UseNpgsql(
    sp.GetRequiredService<IConfiguration>().GetConnectionString("Erp")
    ?? "Host=localhost;Port=5432;Database=erp;Username=erp;Password=erp",
    npgsql => npgsql.EnableRetryOnFailure(1, TimeSpan.FromMilliseconds(200), null).CommandTimeout(5)));

builder.Services.AddSingleton<InvoiceExporter>();

// Distributed tracing: only when an OpenTelemetry collector is configured (Docker stack sets it).
if (!string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
{
    builder.Services.AddOpenTelemetry()
        .ConfigureResource(r => r.AddService("minierp-api"))
        .WithTracing(t => t
            .AddAspNetCoreInstrumentation()
            .AddNpgsql()                  // a span for every SQL command
            .AddOtlpExporter());
}

var app = builder.Build();

// Start even if the database is down, and keep trying to create the schema in the background.
// Kubernetes deploy 1 (15 Dec 2026): pods started before Postgres, tried once, never retried,
// so every request got a 503 while /health still said OK.
var schemaReady = false;
_ = Task.Run(async () =>
{
    while (!schemaReady)
    {
        try
        {
            using var scope = app.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<ErpDb>().Database.EnsureCreatedAsync();
            schemaReady = true;
            app.Logger.LogInformation("Database schema ready.");
        }
        catch (Exception e) when (IsDatabaseFailure(e))
        {
            app.Logger.LogWarning("Database not reachable yet; retrying in 2s. ({Error})", e.Message);
            await Task.Delay(2000);
        }
    }
});

// Security headers on every response (checked by SecurityTests and the ZAP scan).
// ZAP run 1 (15 Dec 2026): 1 Medium + 4 Low header alerts, fixed here.
app.Use(async (ctx, next) =>
{
    var h = ctx.Response.Headers;
    h["X-Content-Type-Options"] = "nosniff";
    h["X-Frame-Options"] = "DENY";
    // frame-ancestors, form-action and base-uri do NOT fall back to default-src, so set them explicitly.
    h["Content-Security-Policy"] = "default-src 'self'; frame-ancestors 'none'; form-action 'self'; base-uri 'self'";
    h["Referrer-Policy"] = "no-referrer";
    h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=(), usb=()";
    h["Cross-Origin-Opener-Policy"] = "same-origin";
    h["Cross-Origin-Embedder-Policy"] = "require-corp";
    h["Cross-Origin-Resource-Policy"] = "same-origin";
    // Tenant data must never be stored by shared caches.
    if (ctx.Request.Path.StartsWithSegments("/api"))
        h["Cache-Control"] = "no-store";
    await next();
});

// Database trouble becomes a clear 503, never a hang or a raw stack trace.
app.Use(async (ctx, next) =>
{
    try { await next(); }
    catch (Exception e) when (IsDatabaseFailure(e))
    {
        if (ctx.Response.HasStarted) throw;
        ctx.Response.StatusCode = 503;
        ctx.Response.Headers["Retry-After"] = "5";
        await ctx.Response.WriteAsJsonAsync(new { title = "Database unavailable, please retry", status = 503 });
    }
});

app.UseDefaultFiles();
app.UseStaticFiles();

// Liveness: the process is running. Readiness: it can actually serve requests (database + schema).
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapGet("/health/ready", async (ErpDb db) =>
{
    if (!schemaReady) return Results.Json(new { status = "starting", reason = "schema not ready" }, statusCode: 503);
    try
    {
        return await db.Database.CanConnectAsync()
            ? Results.Ok(new { status = "ready" })
            : Results.Json(new { status = "not ready", reason = "database unreachable" }, statusCode: 503);
    }
    catch (Exception e) when (IsDatabaseFailure(e))
    {
        return Results.Json(new { status = "not ready", reason = "database unreachable" }, statusCode: 503);
    }
});

// Every /api call must say which tenant it is for.
var api = app.MapGroup("/api").AddEndpointFilter(async (ctx, next) =>
{
    var tenant = ctx.HttpContext.Request.Headers["X-Tenant"].ToString();
    if (string.IsNullOrWhiteSpace(tenant))
        return Results.Problem("X-Tenant header is required", statusCode: 401);
    ctx.HttpContext.Items["tenant"] = tenant;
    return await next(ctx);
});

static string TenantOf(HttpContext c) => (string)c.Items["tenant"]!;

static InvoiceDto ToDto(Invoice i) => new(i.Id, i.Customer, i.Subtotal, i.Gst, i.Total,
    i.Lines.Select(l => new LineDto(l.Description, l.Quantity, l.UnitPrice, Money.Round(l.Quantity * l.UnitPrice))).ToList());

// Paged list: body stays a plain array (contract unchanged), total count in X-Total-Count.
// Fix for the load-test finding: the unpaged list grew with every invoice (2.8 GB in 4 minutes).
api.MapGet("/invoices", async (HttpContext c, ErpDb db, int? page, int? pageSize) =>
{
    var p = page ?? 1;
    var size = pageSize ?? 50;
    if (p < 1 || size < 1 || size > 100)
        return Results.ValidationProblem(new Dictionary<string, string[]>
            { ["paging"] = ["page must be 1 or more; pageSize must be 1 to 100."] });

    var tenant = TenantOf(c);
    var query = db.Invoices.Where(i => i.Tenant == tenant);
    c.Response.Headers["X-Total-Count"] = (await query.CountAsync()).ToString();
    var list = await query.Include(i => i.Lines).OrderBy(i => i.Id)
        .Skip((p - 1) * size).Take(size).ToListAsync();
    return Results.Ok(list.Select(ToDto));
});

api.MapGet("/invoices/{id:int}", async (int id, HttpContext c, ErpDb db) =>
{
    var tenant = TenantOf(c);
    var inv = await db.Invoices.Include(i => i.Lines).FirstOrDefaultAsync(i => i.Id == id && i.Tenant == tenant);
    // 404, not 403: never confirm that another tenant's record exists.
    return inv is null ? Results.NotFound() : Results.Ok(ToDto(inv));
});

api.MapPost("/invoices", async (InvoiceRequest req, HttpContext c, ErpDb db) =>
{
    var errors = new Dictionary<string, string[]>();
    if (string.IsNullOrWhiteSpace(req.Customer) || req.Customer.Length > 100)
        errors["customer"] = ["Customer is required (max 100 characters)."];
    if (req.Lines is null || req.Lines.Count == 0)
        errors["lines"] = ["At least one line is required."];
    else if (req.Lines.Any(l => l.Quantity <= 0 || l.UnitPrice < 0 || string.IsNullOrWhiteSpace(l.Description)))
        errors["lines"] = ["Each line needs a description, quantity above 0 and a price of 0 or more."];
    if (errors.Count > 0) return Results.ValidationProblem(errors);

    var lines = req.Lines!.Select(l => new InvoiceLine { Description = l.Description, Quantity = l.Quantity, UnitPrice = l.UnitPrice }).ToList();
    var totals = InvoiceCalculator.Calculate(lines.Select(l => (l.Quantity, l.UnitPrice)));
    var inv = new Invoice
    {
        Tenant = TenantOf(c), Customer = req.Customer.Trim(), Lines = lines,
        Subtotal = totals.Subtotal, Gst = totals.Gst, Total = totals.Total
    };
    db.Invoices.Add(inv);
    await db.SaveChangesAsync();
    return Results.Created($"/api/invoices/{inv.Id}", ToDto(inv));
});

// Export an invoice to S3 and publish an event on SQS (LocalStack locally).
api.MapPost("/invoices/{id:int}/export", async (int id, HttpContext c, ErpDb db, InvoiceExporter exporter) =>
{
    if (!exporter.Enabled) return Results.Problem("Export is not configured", statusCode: 503);
    var tenant = TenantOf(c);
    var inv = await db.Invoices.Include(i => i.Lines).FirstOrDefaultAsync(i => i.Id == id && i.Tenant == tenant);
    if (inv is null) return Results.NotFound();
    var key = await exporter.ExportAsync(tenant, ToDto(inv));
    return Results.Accepted(value: new { key });
});

app.Run();

// Chaos run 1 found EF's RetryLimitExceededException escaping as a 500: it does not inherit from the
// types first checked. Walk the whole inner-exception chain for any database failure.
static bool IsDatabaseFailure(Exception? e)
{
    for (; e != null; e = e.InnerException)
        if (e is NpgsqlException or TimeoutException or System.Net.Sockets.SocketException
            or Microsoft.EntityFrameworkCore.Storage.RetryLimitExceededException)
            return true;
    return false;
}

public partial class Program { }   // lets WebApplicationFactory<Program> host the app in tests
