namespace Tests.Rms.Risk.Mango.Services;

[TestFixture]
public class SingleUseTokenServiceTests
{
    [Test]
    public void GetSingleUseToken_ReturnsUniqueNonEmptyTokens()
    {
        var service = new SingleUseTokenService();

        var first = service.GetSingleUseToken();
        var second = service.GetSingleUseToken();

        Assert.That(first, Is.Not.Empty);
        Assert.That(second, Is.Not.EqualTo(first));
    }

    [Test]
    public void CheckSingleUseToken_ConsumesMatchingToken()
    {
        var service = new SingleUseTokenService();
        var token = service.GetSingleUseToken();

        Assert.That(service.CheckSingleUseToken(token), Is.True);
        Assert.That(service.CheckSingleUseToken(token), Is.False);
    }

    [Test]
    public void CheckSingleUseToken_RejectsUnknownToken()
    {
        var service = new SingleUseTokenService();

        Assert.That(service.CheckSingleUseToken(Guid.NewGuid().ToString("N")), Is.False);
    }
}
