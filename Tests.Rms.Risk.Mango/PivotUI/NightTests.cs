using System.Globalization;
using Rms.Risk.Mango.Pivot.UI.Services;

namespace Tests.Rms.Risk.Mango.PivotUI;

[TestFixture]
public class NightTests
{
    [Test]
    public void RandomColorString_ReturnsRgbaComponentsInExpectedRanges()
    {
        var value = Night.RandomColorString();
        var tokens = value[5..^1].Split(',');

        Assert.That(value, Does.StartWith("rgba("));
        Assert.That(tokens, Has.Length.EqualTo(4));
        Assert.That(int.Parse(tokens[0]), Is.InRange(1, 255));
        Assert.That(int.Parse(tokens[1]), Is.InRange(1, 255));
        Assert.That(int.Parse(tokens[2]), Is.InRange(1, 255));
        Assert.That(double.Parse(tokens[3], CultureInfo.InvariantCulture), Is.InRange(0.3, 1.0));
    }

    [Test]
    public void ThemeColors_AreCssHexColors()
    {
        Assert.That(Night.Background, Does.Match("^#[0-9a-fA-F]{6}$"));
        Assert.That(Night.Headers, Does.Match("^#[0-9a-fA-F]{6}$"));
        Assert.That(Night.primary, Does.Match("^#[0-9a-fA-F]{6}$"));
    }
}
