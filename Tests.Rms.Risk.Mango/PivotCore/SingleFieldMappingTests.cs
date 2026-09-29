using Rms.Risk.Mango.Pivot.Core.Models;

namespace Tests.Rms.Risk.Mango.PivotCore;

[TestFixture]
public class SingleFieldMappingTests
{
    [Test]
    public void TypeName_UpdatesRuntimeType()
    {
        var field = new SingleFieldMapping { TypeName = typeof(int).FullName! };

        Assert.That(field.Type, Is.EqualTo(typeof(int)));
        Assert.That(field.TypeName, Is.EqualTo(typeof(int).FullName));
    }

    [Test]
    public void Clone_CreatesIndependentObjectWithSameValues()
    {
        var field = new SingleFieldMapping { Id = 4, Type = typeof(decimal) };

        var clone = field.Clone();

        Assert.That(clone, Is.Not.SameAs(field));
        Assert.That(clone.Id, Is.EqualTo(4));
        Assert.That(clone.Type, Is.EqualTo(typeof(decimal)));
    }

    [Test]
    public void ToString_IncludesIdentityAndType()
    {
        var field = new SingleFieldMapping { Id = 2, Type = typeof(string) };

        Assert.That(field.ToString(), Does.Contain("2"));
        Assert.That(field.ToString(), Does.Contain("System.String"));
    }
}
