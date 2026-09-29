using Rms.Risk.Mango.Pivot.UI.Services;

namespace Tests.Rms.Risk.Mango.PivotUI;

[TestFixture]
public class DateUtilTests
{
    [Test]
    public void DateToIntDate_UsesYearMonthDay()
    {
        Assert.That(DateUtil.DateToIntDate(new DateTime(2025, 2, 3)), Is.EqualTo(20250203));
    }

    [Test]
    public void UnixEpochConversions_RoundTripMilliseconds()
    {
        var value = DateUtil.FromMillisecondsSinceUnixEpoch(123456789);

        Assert.That(DateUtil.ToMillisecondsSinceUnixEpoch(value), Is.EqualTo(123456789));
    }

    [Test]
    public void RoundTime_RemovesSubsecondPrecision()
    {
        var value = DateUtil.RoundTime(new DateTime(2025, 2, 3, 4, 5, 6, 789, DateTimeKind.Utc));

        Assert.That(value, Is.EqualTo(new DateTime(2025, 2, 3, 4, 5, 6, DateTimeKind.Utc)));
    }
}
