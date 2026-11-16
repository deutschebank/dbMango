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
internal class OperationSerializationEdgeCaseTests
{
    [TestCase("$add", "+")]
    [TestCase("$multiply", "*")]
    public void JsonAssociativeOperationsSupportMultipleOperands(string operation, string symbol)
    {
        var json = $$"""[{ "$project": { "result": { "{{operation}}": ["$first", "$second", "$third", 4] } } }]""";
        var ast = LanguageParser.ParseAggregationJsonToAST("collection", json);
        var result = LanguageParser.ParseScriptToAST(ast.AsText()).Pipeline!.AsJson();

        Assert.Multiple(() =>
        {
            Assert.That(ast.AsText(), Does.Contain($"first {symbol} second {symbol} third {symbol} 4"));
            Assert.That(JsonNode.DeepEquals(ast.Pipeline!.AsJson(), JsonNode.Parse(json)), Is.True);
            Assert.That(JsonNode.DeepEquals(result, JsonNode.Parse(json)), Is.True);
        });
    }

    [TestCase("$subtract")]
    [TestCase("$divide")]
    [TestCase("$eq")]
    [TestCase("$gt")]
    public void BinaryOperationsStillRejectExtraOperands(string operation)
    {
        var json = $$"""[{ "$project": { "result": { "{{operation}}": [1, 2, 3] } } }]""";

        Assert.That(() => LanguageParser.ParseAggregationJsonToAST("collection", json),
            Throws.Exception.With.Message.EqualTo($"Operation {operation} must have 2 parameters"));
    }

    [Test]
    public void VariadicMultiplicationPreservesNestedAdditionPrecedence()
    {
        const string json = """
            [{ "$project": { "result": { "$multiply": [2, { "$add": ["$first", "$second"] }, 3] } } }]
            """;
        var ast = LanguageParser.ParseAggregationJsonToAST("collection", json);
        var result = LanguageParser.ParseScriptToAST(ast.AsText()).Pipeline!.AsJson();

        Assert.Multiple(() =>
        {
            Assert.That(ast.AsText(), Does.Contain("2 * (first + second) * 3"));
            Assert.That(JsonNode.DeepEquals(result, JsonNode.Parse(json)), Is.True);
        });
    }

    [Test]
    public void ReverseEqualityUsesVariableAsMatchField()
    {
        var expression = new AstExpressionOperation("==", new AstExpressionString("active"), new AstExpressionVariable("status"));

        Assert.That(expression.AsJson()!.ToJsonString(), Is.EqualTo("{\"status\":\"active\"}"));
    }

    [Test]
    public void GroupableOperationsSerializeAllOperandsInOneFunctionCall()
    {
        var expression = new AstExpressionOperation("+", new AstExpressionNumber(1), new AstExpressionNumber(2), new AstExpressionNumber(3));

        Assert.That(expression.AsJson()!.ToJsonString(), Is.EqualTo("{\"$add\":[1,2,3]}"));
    }

    [Test]
    public void NonGroupableOperationsChainFromLeftToRight()
    {
        var expression = new AstExpressionOperation("-", new AstExpressionNumber(10), new AstExpressionNumber(3), new AstExpressionNumber(2));

        Assert.That(expression.AsJson()!.ToJsonString(), Is.EqualTo("{\"$subtract\":[10,{\"$subtract\":[3,2]}]}"));
    }

    [Test]
    public void FunctionContextDisablesRootMatchShorthand()
    {
        var expression = new AstExpressionOperation("==", new AstExpressionVariable("status"), new AstExpressionString("active"));
        expression.SetProperty(AstExpressionFunctionCall.WithinFunctionProperty, true);

        Assert.That(expression.AsJson()!.ToJsonString(), Is.EqualTo("{\"$eq\":[\"$status\",\"active\"]}"));
    }
}
