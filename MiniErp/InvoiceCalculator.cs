namespace MiniErp;

// Pure business rules, no database: fast to unit test, mutation test and property test.
public static class InvoiceCalculator
{
    public const decimal GstRate = 0.10m;

    public record Totals(decimal Subtotal, decimal Gst, decimal Total);

    // Round half away from zero to cents (5.005 -> 5.01).
    public static decimal RoundCents(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

    public static decimal LineAmount(int quantity, decimal unitPrice)
    {
        if (quantity <= 0) throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be above 0");
        if (unitPrice < 0) throw new ArgumentOutOfRangeException(nameof(unitPrice), "Price cannot be negative");
        return RoundCents(quantity * unitPrice);
    }

    // Each line rounded first, then GST on the subtotal.
    public static Totals Calculate(IEnumerable<(int Quantity, decimal UnitPrice)> lines)
    {
        var list = lines.ToList();
        if (list.Count == 0) throw new ArgumentException("At least one line is required", nameof(lines));
        var subtotal = list.Sum(l => LineAmount(l.Quantity, l.UnitPrice));
        var gst = RoundCents(subtotal * GstRate);
        return new Totals(subtotal, gst, subtotal + gst);
    }
}
