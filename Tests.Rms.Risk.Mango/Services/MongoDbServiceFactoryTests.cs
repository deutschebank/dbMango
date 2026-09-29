using Rms.Risk.Mango.Pivot.Core.Models;

namespace Tests.Rms.Risk.Mango.Services;

[TestFixture]
public class MongoDbServiceFactoryTests
{
    [Test]
    public void GetConfig_UsesConfiguredDatabaseWhenNoOverrideIsProvided()
    {
        var config = new MongoDbConfigRecord { MongoDbDatabase = "configured" };

        var result = MongoDbServiceFactory.GetConfig(config, string.Empty);

        Assert.That(result, Is.SameAs(config));
    }

    [Test]
    public void GetConfig_ClonesConfigAndAppliesDatabaseInstanceOverride()
    {
        var config = new MongoDbConfigRecord { MongoDbDatabase = "configured" };

        var result = MongoDbServiceFactory.GetConfig(config, "instance");

        Assert.That(result, Is.Not.SameAs(config));
        Assert.That(result.MongoDbDatabase, Is.EqualTo("instance"));
        Assert.That(config.MongoDbDatabase, Is.EqualTo("configured"));
    }

    [Test]
    public void GetConfig_UsesDefaultDatabaseProvidedByNewConfig()
    {
        var config = new MongoDbConfigRecord();

        var result = MongoDbServiceFactory.GetConfig(config, string.Empty);

        Assert.That(result, Is.SameAs(config));
        Assert.That(result.MongoDbDatabase, Is.Not.Empty);
    }
}
