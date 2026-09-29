using System.Security.Claims;
using Rms.Service.Bootstrap.Security;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
public class ServerSideTokenStoreTests
{
    [Test]
    public async Task StoreGetAndClear_UsesSubjectClaimAsKey()
    {
        var store = new ServerSideTokenStore();
        var user = Principal("sub", "alice");
        var tokens = Tokens();

        await store.StoreTokensAsync(user, tokens);
        Assert.That(await store.GetTokensAsync(user), Is.SameAs(tokens));

        await store.ClearTokensAsync(user);
        Assert.That(await store.GetTokensAsync(user), Is.Null);
    }

    [Test]
    public void GetId_UsesSupportedClaimsInPriorityOrder()
    {
        var store = new ServerSideTokenStore();

        Assert.That(store.GetId(Principal(ClaimTypes.Email, "user@example.com")), Is.EqualTo("user@example.com"));
        Assert.That(store.GetId(Principal("sub", "subject", ClaimTypes.Email, "user@example.com")), Is.EqualTo("subject"));
    }

    [Test]
    public async Task StoreTokens_WithoutIdentityDoesNotPersistTokens()
    {
        var store = new ServerSideTokenStore();
        var user = new ClaimsPrincipal();

        await store.StoreTokensAsync(user, Tokens());

        Assert.That(await store.GetTokensAsync(user), Is.Null);
    }

    private static ClaimsPrincipal Principal(params string[] claims)
    {
        var identity = new ClaimsIdentity();
        for (var i = 0; i < claims.Length; i += 2)
            identity.AddClaim(new Claim(claims[i], claims[i + 1]));
        return new ClaimsPrincipal(identity);
    }

    private static UserTokens Tokens()
    {
        var tokens = new UserTokens();
        tokens.UpdateTokens(Token(DateTime.UtcNow.AddHours(1)), null);
        return tokens;
    }

    private static string Token(DateTime expiry) =>
        new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(
            new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(expires: expiry));
}
