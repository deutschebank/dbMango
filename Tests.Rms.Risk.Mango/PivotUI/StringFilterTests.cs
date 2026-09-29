using Rms.Risk.Mango.Pivot.UI.Services;

namespace Tests.Rms.Risk.Mango.PivotUI;

[TestFixture]
public class StringFilterTests
{
    [Test]
    public void IsMatch_RequiresAllWhitespaceSeparatedTermsIgnoringCase()
    {
        var filter = new StringFilter("alpha beta");

        Assert.That(filter.IsMatch("BETA alpha value"), Is.True);
        Assert.That(filter.IsMatch("alpha only"), Is.False);
    }

    [Test]
    public void IsMatch_SupportsWildcardAndSingleCharacterPatterns()
    {
        var filter = new StringFilter("report-?.json");

        Assert.That(filter.IsMatch("REPORT-a.json"), Is.True);
        Assert.That(filter.IsMatch("report-ab.json"), Is.False);
    }

    [Test]
    public void Filter_WithoutSearchTextReturnsAllInputs()
    {
        var values = new StringFilter().Filter(["one", "two"]).ToArray();

        Assert.That(values, Is.EqualTo(new[] { "one", "two" }));
    }
}
