using Rms.Risk.Mango.Pivot.Core.Models;

namespace Tests.Rms.Risk.Mango.PivotCore;

[TestFixture]
public class FieldMappingTests
{
    [Test]
    public void MapAndUnmapField_UseConfiguredIdentifier()
    {
        var mapping = new FieldMapping(true) { ["Trade.PV"] = new() { Id = 7 } };

        Assert.That(mapping.MapField("Trade.PV"), Is.EqualTo("f7"));
        Assert.That(mapping.UnmapField("f7"), Is.EqualTo("Trade.PV"));
    }

    [Test]
    public void IndexerAndContainsKey_SupportSpaceSeparatedAlias()
    {
        var mapping = new FieldMapping(true) { ["Trade PV"] = new() { Id = 1 } };

        Assert.That(mapping.ContainsKey("Trade.PV"), Is.True);
        Assert.That(mapping["Trade.PV"].Id, Is.EqualTo(1));
    }

    [Test]
    public void MapAllFields_ReplacesMappedReferencesButNotUnrelatedText()
    {
        var mapping = new FieldMapping(true) { ["PV"] = new() { Id = 3 } };

        var json = mapping.MapAllFields("{ \"value\": \"$PV\", \"description\": \"PV\" }", false);

        Assert.That(json, Does.Contain("$f3"));
        Assert.That(json, Does.Contain("\"PV\""));
    }
}
