using Microsoft.EntityFrameworkCore;

namespace MiniErp;

// A tiny multi-tenant invoicing system: every row belongs to one tenant (customer organisation).
public class Invoice
{
    public int Id { get; set; }
    public string Tenant { get; set; } = "";
    public string Customer { get; set; } = "";
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public decimal Subtotal { get; set; }
    public decimal Gst { get; set; }
    public decimal Total { get; set; }
    public List<InvoiceLine> Lines { get; set; } = new();
}

public class InvoiceLine
{
    public int Id { get; set; }
    public int InvoiceId { get; set; }
    public string Description { get; set; } = "";
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

public class ErpDb(DbContextOptions<ErpDb> options) : DbContext(options)
{
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceLine> InvoiceLines => Set<InvoiceLine>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Invoice>().HasIndex(i => i.Tenant);
        b.Entity<Invoice>().Property(i => i.Customer).HasMaxLength(100);
    }
}

public record LineRequest(string Description, int Quantity, decimal UnitPrice);
public record InvoiceRequest(string Customer, List<LineRequest> Lines);
public record LineDto(string Description, int Quantity, decimal UnitPrice, decimal Amount);
public record InvoiceDto(int Id, string Customer, decimal Subtotal, decimal Gst, decimal Total, List<LineDto> Lines);

public static class Money
{
    public const decimal GstRate = InvoiceCalculator.GstRate;
    public static decimal Round(decimal v) => InvoiceCalculator.RoundCents(v);
}
