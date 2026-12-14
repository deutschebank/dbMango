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
using Rms.Risk.Mango.Components.Commands;

namespace Tests.Rms.Risk.Mango.Commands;

[TestFixture]
internal class MongoCommandAttributeTests
{
    [Test]
    public void Constructor_ExposesCommandMetadata()
    {
        var attribute = new MongoCommandAttribute(CmdType.Admin, "compact", "Maintenance");

        Assert.That(attribute.Type, Is.EqualTo(CmdType.Admin));
        Assert.That(attribute.Name, Is.EqualTo("compact"));
        Assert.That(attribute.Group, Is.EqualTo("Maintenance"));
    }

    [TestCase(CmdType.Hidden)]
    [TestCase(CmdType.Read)]
    [TestCase(CmdType.Write)]
    [TestCase(CmdType.Admin)]
    public void Constructor_PreservesEveryCommandType(CmdType type)
    {
        Assert.That(new MongoCommandAttribute(type, "command", "group").Type, Is.EqualTo(type));
    }
}
