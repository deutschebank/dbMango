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
internal class AggregationLogicalOperationTests
{
    [Test]
    public void SingleLogicalOperandIsReducedToItsExpression()
    {
        var ast = LanguageParser.ParseAggregationJsonToAST("collection", "[{ \"$match\": { \"$and\": [{ \"status\": \"active\" }] } }]");
        var stage = ast.Pipeline!.Children.OfType<AstStageWhere>().Single();

        Assert.That(stage.Expression, Is.TypeOf<AstExpressionOperation>());
        Assert.That(stage.AsJson()!.ToJsonString(), Is.EqualTo("{\"$match\":{\"status\":\"active\"}}"));
    }

    [Test]
    public void TwoLogicalOperandsAreRepresentedAsBinaryOperation()
    {
        var ast = LanguageParser.ParseAggregationJsonToAST("collection", "[{ \"$match\": { \"$or\": [{ \"status\": \"active\" }, { \"priority\": 1 }] } }]");
        var stage = ast.Pipeline!.Children.OfType<AstStageWhere>().Single();
        var expression = (AstExpressionOperation)stage.Expression;

        Assert.Multiple(() =>
        {
            Assert.That(expression.Operator, Is.EqualTo(AstExpressionOperation.OperationType.OR));
            Assert.That(expression.Args, Has.Count.EqualTo(2));
        });
    }

    [Test]
    public void ThreeLogicalOperandsAreJoinedRecursively()
    {
        var ast = LanguageParser.ParseAggregationJsonToAST("collection", "[{ \"$match\": { \"$and\": [{ \"a\": 1 }, { \"b\": 2 }, { \"c\": 3 }] } }]");
        var stage = ast.Pipeline!.Children.OfType<AstStageWhere>().Single();
        var expression = (AstExpressionBrackets)stage.Expression;

        Assert.That(expression.Expression, Is.TypeOf<AstExpressionOperation>());
    }
}
