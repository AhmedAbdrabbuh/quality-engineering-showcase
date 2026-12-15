using FsProperty = FsCheck.NUnit.PropertyAttribute;
using MiniErp;
using NUnit.Framework;

namespace UnitTests;

// Property-based tests: instead of a handful of examples, FsCheck generates thousands of random
// invoices and checks rules that must ALWAYS hold. On failure it shrinks to the smallest breaking case.
[TestFixture, Category("unit"), Category("property")]
public class InvoicePropertyTests
{
    // Map random ints to realistic invoices: 1 to 10 lines, quantity 1 to 1,000, price $0.000 to $99,999.999
    private static List<(int, decimal)> Lines(int[] seeds)
    {
        var lines = new List<(int, decimal)>();
        for (var i = 0; i + 1 < seeds.Length && lines.Count < 10; i += 2)
            lines.Add((1 + Math.Abs(seeds[i] % 1000), Math.Abs(seeds[i + 1] % 100_000_000) / 1000m));
        if (lines.Count == 0) lines.Add((1, 1m));
        return lines;
    }

    private static bool HasAtMostTwoDecimals(decimal v) => v == Math.Round(v, 2);

    [FsProperty(MaxTest = 10000)]
    public void Total_AlwaysEqualsSubtotalPlusGst(int[] seeds)
    {
        var t = InvoiceCalculator.Calculate(Lines(seeds));
        Assert.That(t.Total, Is.EqualTo(t.Subtotal + t.Gst));
    }

    [FsProperty(MaxTest = 10000)]
    public void Gst_IsTenPercentWithinHalfACent(int[] seeds)
    {
        var t = InvoiceCalculator.Calculate(Lines(seeds));
        Assert.That(Math.Abs(t.Gst - t.Subtotal * 0.10m), Is.LessThanOrEqualTo(0.005m));
    }

    [FsProperty(MaxTest = 10000)]
    public void AllMoneyValues_HaveAtMostTwoDecimals(int[] seeds)
    {
        var t = InvoiceCalculator.Calculate(Lines(seeds));
        Assert.That(HasAtMostTwoDecimals(t.Subtotal) && HasAtMostTwoDecimals(t.Gst) && HasAtMostTwoDecimals(t.Total), Is.True,
            $"Subtotal {t.Subtotal}, GST {t.Gst}, Total {t.Total}");
    }

    [FsProperty(MaxTest = 10000)]
    public void LineOrder_DoesNotChangeTotal(int[] seeds)
    {
        var lines = Lines(seeds);
        var forward = InvoiceCalculator.Calculate(lines);
        var reversed = InvoiceCalculator.Calculate(Enumerable.Reverse(lines));
        Assert.That(reversed, Is.EqualTo(forward));
    }

    [FsProperty(MaxTest = 10000)]
    public void Subtotal_EqualsSumOfRoundedLines(int[] seeds)
    {
        var lines = Lines(seeds);
        var expected = lines.Sum(l => InvoiceCalculator.RoundCents(l.Item1 * l.Item2));
        Assert.That(InvoiceCalculator.Calculate(lines).Subtotal, Is.EqualTo(expected));
    }
}
