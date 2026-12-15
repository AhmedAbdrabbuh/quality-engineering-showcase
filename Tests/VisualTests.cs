using NUnit.Framework;
using SkiaSharp;
using QeShowcase.Support;

namespace QeShowcase.Tests;

// Visual regression: compare a screenshot with an approved baseline, pixel by pixel.
// First run creates the baseline (Inconclusive). Delete a baseline file to approve a new look.
[TestFixture, Category("regression"), Category("visual")]
public class VisualTests : BaseTest
{
    private const double TolerancePercent = 0.5;   // allow tiny anti-aliasing noise

    private static string BaselineDir => Path.GetFullPath(Path.Combine(
        TestContext.CurrentContext.TestDirectory, "..", "..", "..", "VisualBaselines"));

    [SetUp]
    public async Task Arrange()
    {
        await Page.SetViewportSizeAsync(1000, 600);
        await ErpPage.ServeUiAsync(Page);
        await Page.RouteAsync("**/api/invoices", r => r.FulfillAsync(new()
            { ContentType = "application/json", Path = ErpPage.MockFile("invoices.json") }));
        await Page.GotoAsync(ErpPage.Url);
        await Expect(Page.Locator("[data-test=invoice-row]")).ToHaveCountAsync(2);
    }

    // Pixel compare with SkiaSharp (MIT licence). Changed pixels are painted red in the diff image.
    private static double DiffPercent(byte[] a, byte[] b, string diffPath)
    {
        using var img1 = SKBitmap.Decode(a);
        using var img2 = SKBitmap.Decode(b);
        if (img1.Width != img2.Width || img1.Height != img2.Height) return 100;
        using var diff = new SKBitmap(img1.Width, img1.Height);
        long changed = 0;
        for (var y = 0; y < img1.Height; y++)
        for (var x = 0; x < img1.Width; x++)
        {
            var p = img1.GetPixel(x, y); var q = img2.GetPixel(x, y);
            var delta = Math.Abs(p.Red - q.Red) + Math.Abs(p.Green - q.Green) + Math.Abs(p.Blue - q.Blue);
            if (delta > 30) { changed++; diff.SetPixel(x, y, new SKColor(255, 0, 0)); }
            else diff.SetPixel(x, y, new SKColor(p.Red, p.Green, p.Blue, 60));
        }
        using (var data = diff.Encode(SKEncodedImageFormat.Png, 100))
        using (var fs = File.OpenWrite(diffPath)) data.SaveTo(fs);
        return changed * 100.0 / (img1.Width * img1.Height);
    }

    [Test]
    public async Task InvoiceList_MatchesBaseline()
    {
        Directory.CreateDirectory(BaselineDir);
        // Fonts render differently per OS, so each OS keeps its own approved baseline.
        var os = OperatingSystem.IsMacOS() ? "" : OperatingSystem.IsLinux() ? ".linux" : ".windows";
        var baseline = Path.Combine(BaselineDir, $"invoice-list{os}.png");
        var actual = await Page.ScreenshotAsync();

        if (!File.Exists(baseline))
        {
            await File.WriteAllBytesAsync(baseline, actual);
            Assert.Inconclusive($"Baseline created at {baseline}. Review it, then rerun.");
        }

        var diffPath = Path.Combine(TestContext.CurrentContext.WorkDirectory, "invoice-list.diff.png");
        var pct = DiffPercent(await File.ReadAllBytesAsync(baseline), actual, diffPath);
        TestContext.Progress.WriteLine($"[visual] {pct:F3}% of pixels changed (limit {TolerancePercent}%)");
        if (pct > TolerancePercent) TestContext.AddTestAttachment(diffPath, "Visual diff (changed pixels in red)");
        Assert.That(pct, Is.LessThanOrEqualTo(TolerancePercent));
    }

    // Proves the checker works: a small CSS change must be caught.
    [Test]
    public async Task CssChange_IsDetected()
    {
        var before = await Page.ScreenshotAsync();
        await Page.AddStyleTagAsync(new() { Content = "th { background: #ffd54f !important; }" });
        var after = await Page.ScreenshotAsync();

        var pct = DiffPercent(before, after, Path.Combine(TestContext.CurrentContext.WorkDirectory, "css-change.diff.png"));
        TestContext.Progress.WriteLine($"[visual] header colour change = {pct:F3}% of pixels");
        Assert.That(pct, Is.GreaterThan(TolerancePercent), "A visible style change should fail the visual check");
    }
}
