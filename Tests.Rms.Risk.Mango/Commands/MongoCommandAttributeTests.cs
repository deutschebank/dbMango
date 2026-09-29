using Rms.Risk.Mango.Components.Commands;

namespace Tests.Rms.Risk.Mango.Commands;

[TestFixture]
public class MongoCommandAttributeTests
{
    [Test]
    public void Constructor_ExposesCommandMetadata()
    {
        var attribute = new MongoCommandAttribute(CmdType.Admin, "compact", "Maintenance");

        Assert.That(attribute.Type, Is.EqualTo(CmdType.Admin));
        Assert.That(attribute.Name, Is.EqualTo("compact"));
        Assert.That(attribute.Group, Is.EqualTo("Maintenance"));
    }

    [TestCase(CmdType.Hidden)]
    [TestCase(CmdType.Read)]
    [TestCase(CmdType.Write)]
    [TestCase(CmdType.Admin)]
    public void Constructor_PreservesEveryCommandType(CmdType type)
    {
        Assert.That(new MongoCommandAttribute(type, "command", "group").Type, Is.EqualTo(type));
    }
}
