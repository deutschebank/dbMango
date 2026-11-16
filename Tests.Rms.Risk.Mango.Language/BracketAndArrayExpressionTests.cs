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
internal class BracketAndArrayExpressionTests
{
    [Test]
    public void BracketsPreserveInnerExpressionJson()
    {
        var inner = new AstExpressionOperation("+", new AstExpressionNumber(1), new AstExpressionNumber(2));
        var expression = new AstExpressionBrackets(inner);

        Assert.Multiple(() =>
        {
            Assert.That(expression.Expression, Is.SameAs(inner));
            Assert.That(expression.AsJson()!.ToJsonString(), Is.EqualTo("{\"$add\":[1,2]}"));
        });
    }

    [Test]
    public void ExpressionArraySerializesNestedValues()
    {
        var expression = new AstExpressionArray([
            new AstExpressionNumber(1),
            new AstExpressionArray([new AstExpressionString("nested")])
        ]);

        Assert.Multiple(() =>
        {
            Assert.That(expression.Elements, Has.Count.EqualTo(2));
            Assert.That(expression.AsJson()!.ToJsonString(), Is.EqualTo("[1,[\"nested\"]]"));
        });
    }
}
