namespace Tests.Rms.Risk.Mango.Services;

[TestFixture]
public class MenuServiceTests
{
    private readonly string _menu = "test-menu-" + Guid.NewGuid().ToString("N");

    [Test]
    public void AddMenuItem_GetReturnsItemsForRequestedMenuOnly()
    {
        var service = new MenuService();
        service.AddMenuItem(_menu, "Reports", "/reports");
        service.AddMenuItem(_menu + "-other", "Other", "/other");

        var items = service.Get(_menu);

        Assert.That(items, Has.Count.EqualTo(1));
        Assert.That(items[0].Title, Is.EqualTo("Reports"));
    }

    [Test]
    public void GetMenus_ReturnsDistinctSortedMenuNames()
    {
        var service = new MenuService();
        var first = _menu + "-a";
        var second = _menu + "-b";
        service.AddMenuItem(second, "Second", "/second");
        service.AddMenuItem(first, "First", "/first");
        service.AddMenuItem(first, "First again", "/first-again");

        var menus = service.GetMenus();

        Assert.That(menus, Does.Contain(first));
        Assert.That(menus, Does.Contain(second));
        Assert.That(menus.IndexOf(first), Is.LessThan(menus.IndexOf(second)));
    }
}
