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
internal class UnaryExpressionTests
{
    [Test]
    public void PlusReturnsTheOriginalValueJson()
    {
        var expression = new AstExpressionUnary(AstExpressionUnary.OperationType.PLUS, new AstExpressionNumber(5));

        Assert.That(expression.AsJson()!.ToJsonString(), Is.EqualTo("5"));
    }

    [Test]
    public void MinusSerializesAsSubtractFromZero()
    {
        var expression = new AstExpressionUnary(AstExpressionUnary.OperationType.MINUS, new AstExpressionVariable("amount"));

        Assert.That(expression.AsJson()!.ToJsonString(), Is.EqualTo("{\"$subtract\":[[0,\"$amount\"]]}"));
    }

    [Test]
    public void NotSerializesAsMongoNotOperator()
    {
        var expression = new AstExpressionUnary(AstExpressionUnary.OperationType.NOT, new AstExpressionBool(true));

        Assert.That(expression.AsJson()!.ToJsonString(), Is.EqualTo("{\"$not\":[[true]]}"));
    }
}
