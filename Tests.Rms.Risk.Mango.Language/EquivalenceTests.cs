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
namespace Tests.Rms.Risk.Mango.Language;

[TestFixture]
internal class EquivalenceTests
{
    [Test]
    public void EquivalenceRetainsBothJoinFields()
    {
        var equivalence = new AstEquivalence(
            new AstExpressionVariable("customerId"),
            new AstExpressionVariable("id"));

        Assert.Multiple(() =>
        {
            Assert.That(equivalence.Left.Name, Is.EqualTo("customerId"));
            Assert.That(equivalence.Right.Name, Is.EqualTo("id"));
        });
    }

    [Test]
    public void EquivalenceJsonIsExplicitlyUnsupported()
    {
        var equivalence = new AstEquivalence(
            new AstExpressionVariable("customerId"),
            new AstExpressionVariable("id"));

        Assert.That(() => equivalence.AsJson(), Throws.TypeOf<NotImplementedException>());
    }
}
