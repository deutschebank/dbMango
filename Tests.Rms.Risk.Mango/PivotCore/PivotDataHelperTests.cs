using Rms.Risk.Mango.Pivot.Core;

namespace Tests.Rms.Risk.Mango.PivotCore;

[TestFixture]
public class PivotDataHelperTests
{
    private sealed record Row(string Name, int Count);

    [Test]
    public void ToPivotData_ExposesPublicPropertiesAndSourceRows()
    {
        var rows = new List<Row> { new("dbMango", 2) };

        var data = rows.ToPivotData("rows");

        Assert.That(data.Id, Is.EqualTo("rows"));
        Assert.That(data.Headers, Is.EqualTo(new[] { "Name", "Count" }));
        Assert.That(PivotDataHelper.Source<Row>(data, 0), Is.EqualTo(rows[0]));
    }

    [Test]
    public void ToPivotData_AdaptsDictionaryAsKeyValueRows()
    {
        var values = new Dictionary<string, int> { ["items"] = 3 };

        var data = ((IDictionary<string, int>)values).ToPivotData("dictionary");

        Assert.That(data.Headers, Is.EqualTo(new[] { "Key", "Value" }));
        Assert.That(data.Get(0, 0), Is.EqualTo("items"));
        Assert.That(data.Get(1, 0), Is.EqualTo(3));
    }

    [Test]
    public void Source_ReturnsDefaultForUnbackedData()
    {
        var data = new ArrayBasedPivotData(["Name"]);
        data.Add(["value"]);

        Assert.That(PivotDataHelper.Source<string>(data, 0), Is.Null);
    }
}
