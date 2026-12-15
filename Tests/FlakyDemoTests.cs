using NUnit.Framework;

namespace QeShowcase.Tests;

// Deliberately flaky, for demonstrating tools/flaky-detector.sh. [Explicit]: never runs by default.
[TestFixture, Explicit("Demo for the flaky-test detector"), Category("flakydemo")]
public class FlakyDemoTests
{
    [Test]
    public void SimulatedRaceCondition_FailsAboutOneInThree()
    {
        // Stands in for a real race: e.g. asserting before an async save has finished.
        Assert.That(Random.Shared.Next(3), Is.Not.EqualTo(0), "Lost the race this time");
    }
}
