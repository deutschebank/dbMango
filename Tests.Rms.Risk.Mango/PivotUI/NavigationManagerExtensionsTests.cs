using Microsoft.AspNetCore.Components;
using Rms.Risk.Mango.Pivot.UI.Services;

namespace Tests.Rms.Risk.Mango.PivotUI;

[TestFixture]
public class NavigationManagerExtensionsTests
{
    [Test]
    public void TryGetQueryString_ConvertsSupportedPrimitiveTypes()
    {
        var nav = new TestNavigationManager("https://localhost/page?count=12&amount=4.5&name=dbMango");

        Assert.That(nav.TryGetQueryString<int>("count"), Is.EqualTo(12));
        Assert.That(nav.TryGetQueryString<decimal>("amount"), Is.EqualTo(4.5m));
        Assert.That(nav.TryGetQueryString<string>("name"), Is.EqualTo("dbMango"));
    }

    [Test]
    public void TryGetQueryString_ReturnsDefaultForMissingOrInvalidValues()
    {
        var nav = new TestNavigationManager("https://localhost/page?count=no");

        Assert.That(nav.TryGetQueryString("count", 3), Is.EqualTo(3));
        Assert.That(nav.TryGetQueryString("missing", "fallback"), Is.EqualTo("fallback"));
    }

    [Test]
    public void GetQueryParameters_JoinsRepeatedValues()
    {
        var nav = new TestNavigationManager("https://localhost/page?tag=one&tag=two");

        Assert.That(nav.GetQueryParameters()["tag"], Is.EqualTo("one,two"));
    }

    private sealed class TestNavigationManager : NavigationManager
    {
        public TestNavigationManager(string uri) => Initialize("https://localhost/", uri);
        protected override void NavigateToCore(string uri, NavigationOptions options) { }
    }
}
