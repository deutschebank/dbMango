using Rms.Risk.Mango.Pivot.Core;

namespace Tests.Rms.Risk.Mango.PivotCore;

[TestFixture]
public class PivotedDataHelpersTests
{
    [Test]
    public void CopyToCsv_WritesHeadersAndQuotesTextValues()
    {
        var data = Data();

        Assert.That(data.CopyToCsv().Replace("\r", ""), Is.EqualTo("Name,Count\n\"dbMango\",2\n"));
    }

    [Test]
    public void WriteToCsv_AppliesConfiguredNumericFormat()
    {
        var writer = new StringWriter();

        var count = Data().WriteToCsv(writer, formats: new() { ["Count"] = "0.00" });

        Assert.That(count, Is.EqualTo(1));
        Assert.That(writer.ToString().Replace("\r", ""), Is.EqualTo("Name,Count\n\"dbMango\",2.00\n"));
    }

    [Test]
    public void WriteToCsv_CanOmitHeader()
    {
        var writer = new StringWriter();

        Data().WriteToCsv(writer, writeHeader: false);

        Assert.That(writer.ToString().Replace("\r", ""), Is.EqualTo("\"dbMango\",2\n"));
    }

    private static ArrayBasedPivotData Data()
    {
        var data = new ArrayBasedPivotData(["Name", "Count"]);
        data.Add(["dbMango", 2d]);
        return data;
    }
}
