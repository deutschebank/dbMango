using Rms.Risk.Mango.Pivot.Core;

namespace Tests.Rms.Risk.Mango.PivotCore;

[TestFixture]
public class HighlightingTests
{
    [Test]
    public void Constructor_UsesDisabledUnboundedDefaults()
    {
        var highlighting = new Highlighting();

        Assert.That(highlighting.Mode, Is.EqualTo(Highlighting.HighlightingMode.Off));
        Assert.That(highlighting.MinBound, Is.EqualTo(double.MinValue));
        Assert.That(highlighting.MaxBound, Is.EqualTo(double.MaxValue));
    }

    [Test]
    public void Properties_PreserveConfiguredHeatMapBounds()
    {
        var highlighting = new Highlighting
        {
            Mode = Highlighting.HighlightingMode.HeatMap,
            MinBound = -10,
            MaxBound = 10
        };

        Assert.That(highlighting.Mode, Is.EqualTo(Highlighting.HighlightingMode.HeatMap));
        Assert.That(highlighting.MinBound, Is.EqualTo(-10));
        Assert.That(highlighting.MaxBound, Is.EqualTo(10));
    }
}
