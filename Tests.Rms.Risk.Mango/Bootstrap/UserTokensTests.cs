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

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
internal class UserTokensTests
{
    [Test]
    public void UpdateTokens_StoresTokenExpiryAndReportsUpdate()
    {
        var tokens = new UserTokens();
        var access = Token(DateTime.UtcNow.AddHours(1));

        var updated = tokens.UpdateTokens(access, null);

        Assert.That(updated, Is.True);
        Assert.That(tokens.AccessToken, Is.EqualTo(access));
        Assert.That(tokens.IsAccessTokenExpired, Is.False);
    }

    [Test]
    public void UpdateTokens_DoesNotReplaceNewerAccessTokenWithOlderToken()
    {
        var tokens = new UserTokens();
        var newer = Token(DateTime.UtcNow.AddHours(2));
        tokens.UpdateTokens(newer, null);

        tokens.UpdateTokens(Token(DateTime.UtcNow.AddHours(1)), null);

        Assert.That(tokens.AccessToken, Is.EqualTo(newer));
    }

    [Test]
    public void Clear_RemovesAllTokens()
    {
        var tokens = new UserTokens();
        tokens.UpdateTokens(Token(DateTime.UtcNow.AddHours(1)), Token(DateTime.UtcNow.AddHours(1)));

        tokens.Clear();

        Assert.That(tokens.AccessToken, Is.Null);
        Assert.That(tokens.RefreshToken, Is.Null);
    }

    private static string Token(DateTime expiry) =>
        new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(
            new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(expires: expiry));
}
