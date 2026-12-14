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
using Microsoft.Extensions.Options;
using Rms.Risk.Mango;

namespace Tests.Rms.Risk.Mango.Services;

[TestFixture]
internal class DocumentationServiceTests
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
