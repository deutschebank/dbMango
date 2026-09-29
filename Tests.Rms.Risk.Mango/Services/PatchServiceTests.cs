using Microsoft.AspNetCore.Authorization;
using Rms.Risk.Mango.Interfaces;
using Rms.Risk.Mango.Services.Context;

namespace Tests.Rms.Risk.Mango.Services;

[TestFixture]
public class PatchServiceTests
{
    private PatchService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _service = new PatchService(
            Mock.Of<IUserSession>(),
            Mock.Of<IAuthorizationService>(),
            Mock.Of<IDatabaseConfigurationService>());
    }

    [TestCase("find")]
    [TestCase("insert")]
    [TestCase("aggregate")]
    public void IsCRUDCommand_ReturnsTrueForSupportedCommands(string command)
    {
        Assert.That(_service.IsCRUDCommand(BsonDocument.Parse($"{{ {command}: 'items' }}")), Is.True);
    }

    [Test]
    public void IsCRUDCommand_ReturnsFalseForUnsupportedWriteCommand()
    {
        Assert.That(_service.IsCRUDCommand(BsonDocument.Parse("{ create: 'items' }")), Is.False);
    }

    [Test]
    public void CheckCRUDCommands_SkipsValidationWhenCrudRestrictionIsDisabled()
    {
        var record = new PatchRecord { OnlyCRUDCommands = false };

        Assert.That(() => _service.CheckCRUDCommands(record), Throws.Nothing);
    }
}
