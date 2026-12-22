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
using Rms.Risk.Mango.Pivot.Core.Models;

namespace Tests.Rms.Risk.Mango.PivotCore;

[TestFixture]
internal class SingleFieldMappingTests
{
    [Test]
    public void TypeName_UpdatesRuntimeType()
    {
        var field = new SingleFieldMapping { TypeName = typeof(int).FullName! };

        Assert.That(field.Type, Is.EqualTo(typeof(int)));
        Assert.That(field.TypeName, Is.EqualTo(typeof(int).FullName));
    }

    [Test]
    public void Clone_CreatesIndependentObjectWithSameValues()
    {
        var field = new SingleFieldMapping { Id = 4, Type = typeof(decimal) };

        var clone = field.Clone();

        Assert.That(clone, Is.Not.SameAs(field));
        Assert.That(clone.Id, Is.EqualTo(4));
        Assert.That(clone.Type, Is.EqualTo(typeof(decimal)));
    }

    [Test]
    public void ToString_IncludesIdentityAndType()
    {
        var field = new SingleFieldMapping { Id = 2, Type = typeof(string) };

        Assert.That(field.ToString(), Does.Contain("2"));
        Assert.That(field.ToString(), Does.Contain("System.String"));
    }
}
