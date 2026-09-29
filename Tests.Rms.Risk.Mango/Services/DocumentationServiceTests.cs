using Microsoft.Extensions.Options;
using Rms.Risk.Mango;

namespace Tests.Rms.Risk.Mango.Services;

[TestFixture]
public class DocumentationServiceTests
{
    [Test]
    public async Task TryGetHint_ReturnsNullWhenDocumentationUrlIsNotConfigured()
    {
        var service = CreateService(null);

        Assert.That(await service.TryGetHint("find"), Is.Null);
    }

    [Test]
    public async Task TryGetMarkdown_ReturnsNullForShortCommandName()
    {
        var service = CreateService("https://example.invalid/");

        Assert.That(await service.TryGetMarkdown("get"), Is.Null);
    }

    [Test]
    public async Task TryGetHint_DoesNotUseHttpClientForShortCommandName()
    {
        var factory = new Mock<IHttpClientFactory>(MockBehavior.Strict);
        var service = new DocumentationService(Options.Create(new DbMangoSettings { MongoDbDocUrl = "https://example.invalid/" }), factory.Object);

        Assert.That(await service.TryGetHint("abc"), Is.Null);
        factory.VerifyNoOtherCalls();
    }

    private static DocumentationService CreateService(string? url) =>
        new(Options.Create(new DbMangoSettings { MongoDbDocUrl = url }), Mock.Of<IHttpClientFactory>());
}
