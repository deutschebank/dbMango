using Rms.Service.Bootstrap.Security;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
public class TokenRefreshHelperTests
{
    [Test]
    public async Task UpdateAccessTokenIfNeeded_ReturnsNullWithoutAccessToken()
    {
        var result = await TokenRefreshHelper.UpdateAccessTokenIfNeeded(new ServiceProviderStub(), new UserTokens());

        Assert.That(result, Is.Null);
    }

    private sealed class ServiceProviderStub : IServiceProvider
    {
        public object? GetService(Type serviceType) => null;
    }
}
