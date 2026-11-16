/* 
 *                                dbMango
 *
 * Copyright 2025 Deutsche Bank AG
 * SPDX-License-Identifier: Apache-2.0
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *     http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */
using Rms.Risk.Mango.Interfaces;
using Rms.Service.Bootstrap.Security;
using System.Security.Claims;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
internal class ServerSideTokenStoreTests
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
