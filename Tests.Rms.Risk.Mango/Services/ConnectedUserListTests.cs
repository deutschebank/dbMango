namespace Tests.Rms.Risk.Mango.Services;

[TestFixture]
public class ConnectedUserListTests
{
    [Test]
    public void Add_AddsUserToSnapshot()
    {
        var list = new ConnectedUserList();
        var user = new ConnectedUser { Name = "alice" };

        list.Add(user);

        Assert.That(list.Users, Does.Contain(user));
    }

    [Test]
    public void Remove_RemovesPreviouslyAddedUser()
    {
        var list = new ConnectedUserList();
        var user = new ConnectedUser { Name = "alice" };
        list.Add(user);

        list.Remove(user);

        Assert.That(list.Users, Does.Not.Contain(user));
    }

    [Test]
    public void Add_PreservesDistinctSessionsForSameUser()
    {
        var list = new ConnectedUserList();
        var first = new ConnectedUser { Name = "alice" };
        var second = new ConnectedUser { Name = "alice" };

        list.Add(first);
        list.Add(second);

        Assert.That(list.Users, Has.Count.EqualTo(2));
    }
}
