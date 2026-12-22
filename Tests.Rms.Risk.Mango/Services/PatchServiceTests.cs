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
using Microsoft.AspNetCore.Authorization;
using Rms.Risk.Mango.Interfaces;
using Rms.Risk.Mango.Services.Context;

namespace Tests.Rms.Risk.Mango.Services;

[TestFixture]
internal class PatchServiceTests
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
