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
internal class AggregationFunctionArgumentTests
{
    [TestCase("""{ "$sum": { "$ifNull": ["$amount", 0.0] } }""", "sum( ifNull(")]
    [TestCase("""{ "$sum": { "$add": ["$first", "$second", "$third"] } }""", "sum(")]
    public void NestedArrayOperatorsRemainUnnamedFunctionArguments(string expression, string expectedAfh)
    {
        var function = ParseProjectExpression(expression);
        var json = $$"""[{ "$project": { "result": {{expression}} } }]""";
        var ast = LanguageParser.ParseAggregationJsonToAST("collection", json);
        var result = LanguageParser.ParseScriptToAST(ast.AsText()).Pipeline!.AsJson();

        Assert.Multiple(() =>
        {
            Assert.That(function.NamedArgs, Is.Empty);
            Assert.That(function.UnnamedArgs, Has.Count.EqualTo(1));
            Assert.That(function.AsText(), Does.Contain(expectedAfh));
            Assert.That(JsonNode.DeepEquals(function.AsJson(), JsonNode.Parse(expression)), Is.True);
            Assert.That(JsonNode.DeepEquals(result, JsonNode.Parse(json)), Is.True);
        });
    }

    [Test]
    public void ScalarFunctionArgumentParsesAsSingleUnnamedArgument()
    {
        var function = ParseProjectExpression("{ \"$abs\": \"$amount\" }");

        Assert.Multiple(() =>
        {
            Assert.That(function.UnnamedArgs, Has.Count.EqualTo(1));
            Assert.That(function.NamedArgs, Is.Empty);
            Assert.That(function.AsJson()!.ToJsonString(), Is.EqualTo("{\"$abs\":\"$amount\"}"));
        });
    }

    [Test]
    public void ArrayFunctionArgumentsParseAsUnnamedArguments()
    {
        var function = ParseProjectExpression("{ \"$concat\": [\"$first\", \"$last\"] }");

        Assert.Multiple(() =>
        {
            Assert.That(function.UnnamedArgs, Has.Count.EqualTo(2));
            Assert.That(function.NamedArgs, Is.Empty);
            Assert.That(function.AsJson()!.ToJsonString(), Is.EqualTo("{\"$concat\":[\"$first\",\"$last\"]}"));
        });
    }

    [Test]
    public void ObjectFunctionArgumentsParseAsNamedArgumentsAndArrays()
    {
        var function = ParseProjectExpression("{ \"$dateFromParts\": { \"year\": 2025, \"parts\": [1, 2] } }");

        Assert.Multiple(() =>
        {
            Assert.That(function.NamedArgs.Select(argument => argument.Name), Is.EquivalentTo(new[] { "year", "parts" }));
            Assert.That(function.NamedArgs.Single(argument => argument.Name == "parts").Value, Is.TypeOf<AstExpressionArray>());
        });
    }

    private static AstExpressionFunctionCall ParseProjectExpression(string expression)
    {
        var ast = LanguageParser.ParseAggregationJsonToAST("collection", $"[{{ \"$project\": {{ \"result\": {expression} }} }}]");
        var stage = ast.Pipeline!.Children.OfType<AstStageProject>().Single();

        return (AstExpressionFunctionCall)((AstLetExpression)stage.Fields.Single()).Expression;
    }
}
