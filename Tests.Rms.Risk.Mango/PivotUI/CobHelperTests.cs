using Rms.Risk.Mango.Pivot.UI.Services;

namespace Tests.Rms.Risk.Mango.PivotUI;

[TestFixture]
public class CobHelperTests
{
    [TestCase("2025-02-03")]
    [TestCase("03-02-2025")]
    [TestCase("2025-02-03 12:30:00")]
    public void ConvertStringToOffset_ParsesSupportedFormats(string value)
    {
        Assert.That(CobHelper.ConvertStringToOffset(value)!.Value.Date, Is.EqualTo(new DateTime(2025, 2, 3)));
    }

    [Test]
    public void ConvertStringToOffset_RejectsInvalidFormat()
    {
        Assert.That(CobHelper.ConvertStringToOffset("03/02/2025"), Is.Null);
    }

    [Test]
    public void WeekdaysBackward_SkipsWeekendDays()
    {
        Assert.That(CobHelper.WeekdaysBackward(new DateOnly(2025, 2, 3), 1), Is.EqualTo(new DateOnly(2025, 1, 31)));
    }
}
