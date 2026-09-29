using Rms.Risk.Mango.Pivot.UI.Services;

namespace Tests.Rms.Risk.Mango.PivotUI;

[TestFixture]
public class NumbersUtilsTests
{
    [TestCase(0, "0 B")]
    [TestCase(1024, "1 KB")]
    [TestCase(1048576, "1 MB")]
    public void ToHumanReadable_FormatsByteThresholds(long value, string expected)
    {
        Assert.That(NumbersUtils.ToHumanReadable(value), Is.EqualTo(expected));
    }

    [Test]
    public void ToHumanReadable_UsesRequestedFormat()
    {
        Assert.That(NumbersUtils.ToHumanReadable(1536d, "0.0"), Is.EqualTo("1.5 KB"));
    }
}
