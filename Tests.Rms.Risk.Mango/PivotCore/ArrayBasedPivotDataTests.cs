using Rms.Risk.Mango.Pivot.Core;

namespace Tests.Rms.Risk.Mango.PivotCore;

[TestFixture]
public class ArrayBasedPivotDataTests
{
    [Test]
    public void AddAndGet_StoresValuesByColumnAndRow()
    {
        var data = new ArrayBasedPivotData(["Name", "Count"]);
        data.Add(["dbMango", 2]);

        Assert.That(data.Count, Is.EqualTo(1));
        Assert.That(data.Get(0, 0), Is.EqualTo("dbMango"));
        Assert.That(data.Get(1, 0), Is.EqualTo(2));
    }

    [Test]
    public void Indexer_UpdatesExistingCell()
    {
        var data = new ArrayBasedPivotData(["Value"]);
        data.Add([1]);

        data[0, 0] = 2;

        Assert.That(data.Get(0, 0), Is.EqualTo(2));
    }

    [Test]
    public void Get_ReturnsNullForMissingRow()
    {
        var data = new ArrayBasedPivotData(["Value"]);

        Assert.That(data.Get(0, 0), Is.Null);
    }
}
