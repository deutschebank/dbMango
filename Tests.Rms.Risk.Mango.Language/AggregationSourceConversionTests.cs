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
internal class AggregationSourceConversionTests
{
    public sealed record Example(string Script, string Json, AggregationSourceKind Kind, string Name);

    public static IEnumerable<Example> Examples()
    {
        yield return new("FROM DATABASE \"admin\" PIPELINE {\n  INSPECT OPERATIONS {}\n}\n",
            """[{"$currentOp":{}}]""", AggregationSourceKind.Database, "admin");
        yield return new("FROM DOCUMENTS [{\"x\":1}] PIPELINE {\n  LIMIT 1\n}\n",
            """[{"$documents":[{"x":1}]},{"$limit":1}]""", AggregationSourceKind.Documents, "");
        yield return new("FROM DOCUMENTS [] PIPELINE {\n}\n",
            """[{"$documents":[]}]""", AggregationSourceKind.Documents, "");
    }

    private static void CheckAst(AstAggregation ast, Example example)
    {
        Assert.That(ast.SourceKind, Is.EqualTo(example.Kind));
        Assert.That(ast.SourceName, Is.EqualTo(example.Name));
        Assert.That(() => ast.Collection, Throws.InvalidOperationException);
        if (example.Kind == AggregationSourceKind.Database)
        {
            Assert.That(ast.Pipeline!.Stages, Has.Count.EqualTo(1));
            Assert.That(ast.Pipeline.Stages[0], Is.TypeOf<AstStageRawBody>());
            Assert.That(((AstStageRawBody)ast.Pipeline.Stages[0]).StageName, Is.EqualTo("$currentOp"));
        }
        else
        {
            Assert.That(ast.Pipeline!.Stages[0], Is.TypeOf<AstStageStructured>());
            var input = (AstStageStructured)ast.Pipeline.Stages[0];
            Assert.That(input.StageName, Is.EqualTo("$documents"));
            Assert.That(input.Body, Is.TypeOf<JsonArray>());
            Assert.That(input.Body.AsArray().Count, Is.EqualTo(example.Script.Contains("\"x\"") ? 1 : 0));
        }
    }

    [TestCaseSource(nameof(Examples))]
    public void AfhToAstChecksSource(Example example) =>
        CheckAst(LanguageParser.ParseScriptToAST(example.Script), example);

    [TestCaseSource(nameof(Examples))]
    public void JsonToAstChecksSource(Example example) =>
        CheckAst(LanguageParser.ParseAggregationJsonToAST(example.Name,
            JsonNode.Parse(example.Json)!.AsArray(), example.Kind), example);

    [TestCaseSource(nameof(Examples))]
    public void JsonStringToAstChecksSource(Example example) =>
        CheckAst(LanguageParser.ParseAggregationJsonToAST(example.Name, example.Json, example.Kind), example);

    [TestCaseSource(nameof(Examples))]
    public void AfhToJsonChecksJson(Example example) =>
        Assert.That(JsonNode.DeepEquals(LanguageParser.ParseScriptToAST(example.Script).AsJson(),
            JsonNode.Parse(example.Json)), Is.True);

    [TestCaseSource(nameof(Examples))]
    public void JsonToAfhChecksAfh(Example example) =>
        Assert.That(LanguageParser.ParseAggregationJsonToAST(example.Name, JsonNode.Parse(example.Json)!.AsArray(),
            example.Kind).AsText().Replace("\r", ""), Is.EqualTo(example.Script));

    [TestCaseSource(nameof(Examples))]
    public void JsonToAfhToJsonChecksJson(Example example)
    {
        var afh = LanguageParser.ParseAggregationJsonToAST(example.Name,
            JsonNode.Parse(example.Json)!.AsArray(), example.Kind).AsText();
        var json = LanguageParser.ParseScriptToAST(afh).AsJson();
        Assert.That(JsonNode.DeepEquals(json, JsonNode.Parse(example.Json)), Is.True);
    }

    [TestCaseSource(nameof(Examples))]
    public void AfhToJsonToAfhChecksAfh(Example example)
    {
        var json = LanguageParser.ParseScriptToAST(example.Script).AsJson()!.AsArray();
        var afh = LanguageParser.ParseAggregationJsonToAST(example.Name, json, example.Kind).AsText();
        Assert.That(afh.Replace("\r", ""), Is.EqualTo(example.Script));
    }

    [TestCaseSource(nameof(Examples))]
    public void DatabaseCommandDoesNotInventACollection(Example example)
    {
        var command = LanguageParser.ParseScriptToAST(example.Script).AsAggregateCommand();
        Assert.That(command["aggregate"]!.GetValue<int>(), Is.EqualTo(1));
        Assert.That(JsonNode.DeepEquals(command["pipeline"], JsonNode.Parse(example.Json)), Is.True);
    }
}
