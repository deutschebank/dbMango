using Rms.Risk.Mango.Pivot.UI.Services;

namespace Tests.Rms.Risk.Mango.PivotUI;

[TestFixture]
public class JsonHtmlFormatterTests
{
    [Test]
    public void ToHtml_EmptyInputReturnsEmptyPre()
    {
        Assert.That(JsonHtmlFormatter.ToHtml(" "), Is.EqualTo("<pre></pre>"));
    }

    [Test]
    public void ToHtml_FormatsObjectValuesWithTypeColors()
    {
        var html = JsonHtmlFormatter.ToHtml("{\"name\":\"dbMango\",\"count\":2,\"enabled\":true}");

        Assert.That(html, Does.StartWith("<pre>{"));
        Assert.That(html, Does.Contain("\"name\""));
        Assert.That(html, Does.Contain("dbMango"));
        Assert.That(html, Does.Contain("#00d700"));
    }

    [Test]
    public void ToHtml_InvalidJsonHtmlEncodesOriginalText()
    {
        var html = JsonHtmlFormatter.ToHtml("<invalid>");

        Assert.That(html, Is.EqualTo("<pre>&lt;invalid&gt;</pre>"));
    }
}
