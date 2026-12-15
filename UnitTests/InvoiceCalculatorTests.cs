using MiniErp;
using NUnit.Framework;

namespace UnitTests;

// Example-based unit tests for the GST rules. Fast (milliseconds), no browser, no database.
// Stryker mutation testing (stryker-config.json) measures how good these tests are.
[TestFixture, Category("unit")]
public class InvoiceCalculatorTests
{
    // Money values passed as strings and parsed to decimal. Never via double:
    // 5.005 as a double is 5.00499999..., which rounds to 5.00 (found when the first version failed).
    [TestCase(2, "19.99", "39.98")]
    [TestCase(1, "5.005", "5.01")]     // half rounds away from zero, not to even
    [TestCase(1, "5.004", "5.00")]
    [TestCase(3, "0", "0")]            // free item allowed
    public void LineAmount_RoundsToCents(int qty, string price, string expected) =>
        Assert.That(InvoiceCalculator.LineAmount(qty, M(price)), Is.EqualTo(M(expected)));

    private static decimal M(string s) => decimal.Parse(s, System.Globalization.CultureInfo.InvariantCulture);

    [Test]
    public void Calculate_RoundsEachLineThenAddsGst()
    {
        var t = InvoiceCalculator.Calculate([(2, 19.99m), (1, 5.005m)]);
        Assert.Multiple(() =>
        {
            Assert.That(t.Subtotal, Is.EqualTo(44.99m));
            Assert.That(t.Gst, Is.EqualTo(4.50m));
            Assert.That(t.Total, Is.EqualTo(49.49m));
        });
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void LineAmount_RejectsQuantityOfZeroOrLess(int qty)
    {
        // Mutation testing showed the first version only checked the exception TYPE:
        // blanking the message still passed. Now the parameter and the user-facing message are checked too.
        var e = Assert.Throws<ArgumentOutOfRangeException>(() => InvoiceCalculator.LineAmount(qty, 1m));
        Assert.That(e!.ParamName, Is.EqualTo("quantity"));
        Assert.That(e.Message, Does.Contain("Quantity must be above 0"));
    }

    [Test]
    public void LineAmount_RejectsNegativePrice()
    {
        var e = Assert.Throws<ArgumentOutOfRangeException>(() => InvoiceCalculator.LineAmount(1, -0.01m));
        Assert.That(e!.ParamName, Is.EqualTo("unitPrice"));
        Assert.That(e.Message, Does.Contain("Price cannot be negative"));
    }

    [Test]
    public void Calculate_RejectsEmptyInvoice()
    {
        var e = Assert.Throws<ArgumentException>(() => InvoiceCalculator.Calculate([]));
        Assert.That(e!.ParamName, Is.EqualTo("lines"));
        Assert.That(e.Message, Does.Contain("At least one line is required"));
    }
}
