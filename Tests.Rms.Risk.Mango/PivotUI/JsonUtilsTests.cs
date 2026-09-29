using Rms.Risk.Mango.Pivot.UI.Services;

namespace Tests.Rms.Risk.Mango.PivotUI;

[TestFixture]
public class JsonUtilsTests
{
    private sealed class Value { public string Name { get; set; } = string.Empty; }

    [TestCase("{\"name\":\"value\"}", true)]
    [TestCase("[1,2]", true)]
    [TestCase("not json", false)]
    [TestCase("", false)]
    public void IsValidJson_RecognizesObjectAndArrayDocuments(string json, bool expected)
    {
        Assert.That(JsonUtils.IsValidJson(json), Is.EqualTo(expected));
    }

    [Test]
    public void ToJsonAndFromJson_RoundTripObject()
    {
        var json = JsonUtils.ToJson(new Value { Name = "dbMango" });
        var value = JsonUtils.FromJson<Value>(json);

        Assert.That(value!.Name, Is.EqualTo("dbMango"));
    }

    [Test]
    public void FromJson_RejectsHtmlResponse()
    {
        Assert.That(() => JsonUtils.FromJson<Value>("<!doctype html><html/>"), Throws.TypeOf<ApplicationException>());
    }
}
