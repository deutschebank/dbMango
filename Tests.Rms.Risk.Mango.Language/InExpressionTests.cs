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
internal class InExpressionTests
{
    [Test]
    public void InExpressionPreservesVariableAndValues()
    {
        var expression = new AstExpressionIn("category", false, [
            new AstExpressionString("A"),
            new AstExpressionString("B")
        ]);

        Assert.Multiple(() =>
        {
            Assert.That(expression.Variable, Is.EqualTo("category"));
            Assert.That(expression.Not, Is.False);
            Assert.That(expression.Values, Has.Count.EqualTo(2));
            Assert.That(expression.AsJson()!.ToJsonString(), Is.EqualTo("{\"$in\":[[\"category\",\"A\",\"B\"]]}"));
        });
    }

    [Test]
    public void NegatedInExpressionPreservesNegationFlag()
    {
        var expression = new AstExpressionIn("category", true, [new AstExpressionString("A")]);

        Assert.That(expression.Not, Is.True);
    }
}
