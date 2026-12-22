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
namespace Tests.Rms.Risk.Mango.Services;

[TestFixture]
internal class SingleUseTokenServiceTests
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
