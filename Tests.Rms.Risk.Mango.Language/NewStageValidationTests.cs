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
internal class NewStageValidationTests
{
    [TestCase("LIMIT 0")]
    [TestCase("LIMIT -1")]
    [TestCase("LIMIT 1.5")]
    [TestCase("LIMIT 9223372036854775808")]
    [TestCase("SKIP -1")]
    [TestCase("SAMPLE -1")]
    [TestCase("INSPECT INDEXES {} OPTIONS {\"unknown\":true}")]
    [TestCase("SPLIT LARGE EVENTS OPTIONS {\"unknown\":true}")]
    [TestCase("COUNT AS \"\"")]
    [TestCase("COUNT AS \"$invalid\"")]
    [TestCase("COUNT AS \"invalid.name\"")]
    [TestCase("DENSIFY value STEP 0 BOUNDS FULL")]
    [TestCase("DENSIFY value STEP 1 BOUNDS [0, 1, 2]")]
    [TestCase("WINDOW OUTPUT { sum(value) AS total OVER DOCUMENTS [0.5, CURRENT] }")]
    [TestCase("WINDOW OUTPUT { sum(value) AS total OVER DOCUMENTS [UNBOUNDED, CURRENT] UNIT \"day\" }")]
    public void InvalidAfhIsRejected(string stage)
    {
        Assert.That(() => LanguageParser.ParseScriptToAST($"FROM \"data\" PIPELINE {{ {stage} }}").AsJson(),
            Throws.Exception);
    }

    [TestCase("""{"$limit":0}""")]
    [TestCase("""{"$limit":1.5}""")]
    [TestCase("""{"$limit":9223372036854775808}""")]
    [TestCase("""{"$skip":-1}""")]
    [TestCase("""{"$sample":{"size":-1}}""")]
    [TestCase("""{"$count":"a.b"}""")]
    [TestCase("""{"$count":""}""")]
    [TestCase("""{"$count":"$invalid"}""")]
    [TestCase("""{"$limit":1,"$skip":1}""")]
    [TestCase("""{"$indexStats":{"unknown":true}}""")]
    [TestCase("""{"$setWindowFields":{"output":{"n":{"$sum":1,"window":{"documents":[0,1],"range":[0,1]}}}}}""")]
    [TestCase("""{"$setWindowFields":{"output":{"n":{"$sum":1,"window":null}}}}""")]
    [TestCase("""{"$setWindowFields":{"output":{"n":{"$sum":1,"window":{"documents":[0,1,2]}}}}}""")]
    public void InvalidJsonIsRejected(string stage)
    {
        Assert.That(() => LanguageParser.ParseAggregationJsonToAST("data", $"[{stage}]"), Throws.Exception);
    }

    [TestCase("""{"$future":[{"x":null},{}]}""")]
    [TestCase("""{"$future":null}""")]
    [TestCase("""{"$densify":{"field":"x","range":{"step":1,"bounds":"full","future":true}}}""")]
    [TestCase("""{"$setWindowFields":{"output":{"x":{"$sum":1,"window":{"documents":[0,1],"future":true}}}}}""")]
    [TestCase("""{"$fill":{"output":{"x":{"method":"locf","future":true}}}}""")]
    [TestCase("""{"$merge":{"into":{"db":"risk","coll":"totals","future":true}}}""")]
    [TestCase("""{"$merge":"totals"}""")]
    public void UnsupportedBodyUsesWholeStageEscapeWithoutLosingData(string stage)
    {
        var input = JsonNode.Parse($"[{stage}]")!.AsArray();
        var ast = LanguageParser.ParseAggregationJsonToAST("data", input);
        Assert.That(ast.Pipeline!.Stages.Single(), Is.TypeOf<AstStageDo>());
        var restored = LanguageParser.ParseScriptToAST(ast.AsText()).AsJson();
        Assert.That(JsonNode.DeepEquals(input, restored), Is.True, restored?.ToJsonString());
        input.Clear();
        Assert.That(JsonNode.DeepEquals(ast.AsJson(), restored), Is.True, "Imported AST must own its payload.");
    }

    [TestCase("SAMPLE 5 OPTIONS {\"size\":10}")]
    [TestCase("SEARCH {\"index\":\"a\"} OPTIONS {\"index\":\"b\"}")]
    [TestCase("DENSIFY x STEP 1 BOUNDS FULL OPTIONS {\"range\":{\"step\":2,\"bounds\":\"full\"}}")]
    public void OptionsCannotOverrideExplicitNewStageProperties(string stage)
    {
        Assert.That(() => LanguageParser.ParseScriptToAST($"FROM \"data\" PIPELINE {{ {stage} }}").AsJson(),
            Throws.ArgumentException.With.Message.Contains("conflicts"));
    }

    [TestCase("LIMIT 1 GEO NEAR {\"type\":\"Point\",\"coordinates\":[0,0]}")]
    [TestCase("OUT TO \"target\" LIMIT 1")]
    [TestCase("FACET nested PIPELINE { OUT TO \"target\" }")]
    [TestCase("FACET nested PIPELINE { INSPECT INDEXES {} }")]
    [TestCase("MERGE INTO \"target\" WHEN MATCHED PIPELINE { LIMIT 1 }")]
    [TestCase("CHANGE STREAM {\"resumeAfter\":{},\"startAfter\":{}}")]
    [TestCase("SPLIT LARGE EVENTS")]
    [TestCase("CHANGE STREAM {} SPLIT LARGE EVENTS LIMIT 1")]
    public void InvalidExecutionPlacementIsRejected(string stages)
    {
        var ast = LanguageParser.ParseScriptToAST($"FROM \"data\" PIPELINE {{ {stages} }}");
        Assert.That(() => ast.ValidateForExecution(allowWrites: true, allowChangeStreams: true),
            Throws.ArgumentException);
    }

    [TestCase("OUT TO \"target\"")]
    [TestCase("MERGE INTO \"target\"")]
    [TestCase("CHANGE STREAM {}")]
    public void PreviewRejectsWritesAndStreaming(string stage)
    {
        var ast = LanguageParser.ParseScriptToAST($"FROM \"data\" PIPELINE {{ {stage} }}");
        Assert.That(() => ast.ValidateForExecution(), Throws.InvalidOperationException);
    }

    [TestCase("PROJECT COUNT, VALUE AS MAX SORT BY COUNT DESC LIMIT 1",
        """[{"$project":{"COUNT":1,"MAX":"$VALUE"}},{"$sort":{"COUNT":-1}},{"$limit":1}]""")]
    [TestCase("WHERE COUNT == 1 LIMIT 1",
        """[{"$match":{"COUNT":1}},{"$limit":1}]""")]
    public void NewKeywordsRemainUsableAsIdentifiers(string stages, string expectedJson)
    {
        var ast = LanguageParser.ParseScriptToAST($"FROM \"data\" PIPELINE {{ {stages} }}");
        Assert.That(JsonNode.DeepEquals(ast.AsJson(), JsonNode.Parse(expectedJson)), Is.True, ast.AsJson()?.ToJsonString());
    }

    [TestCase("FROM \"data\" PIPELINE { INSPECT OPERATIONS {} }")]
    [TestCase("FROM DATABASE \"risk\" PIPELINE { INSPECT QUERY STATS {} }")]
    [TestCase("FROM DATABASE \"admin\" PIPELINE { INSPECT INDEXES {} }")]
    [TestCase("FROM \"data\" PIPELINE { DOCUMENTS [] }")]
    [TestCase("FROM \"data\" PIPELINE { FACET nested PIPELINE { DOCUMENTS [] } }")]
    public void InvalidSourceContextIsRejected(string script)
    {
        var ast = LanguageParser.ParseScriptToAST(script);
        Assert.That(() => ast.ValidateForExecution(), Throws.ArgumentException);
    }

    [TestCase("FROM DATABASE \"admin\" PIPELINE { INSPECT OPERATIONS {} }")]
    [TestCase("FROM DOCUMENTS [{\"x\":1}] PIPELINE { LIMIT 1 }")]
    [TestCase("FROM \"data\" PIPELINE { UNION WITH PIPELINE { DOCUMENTS [] } }")]
    [TestCase("FROM \"data\" PIPELINE { MERGE INTO \"target\" WHEN MATCHED PIPELINE { SET $$new.value AS value } }")]
    [TestCase("FROM DATABASE \"admin\" PIPELINE { CHANGE STREAM {} SPLIT LARGE EVENTS }")]
    public void ValidCommandContextPassesValidation(string script)
    {
        var ast = LanguageParser.ParseScriptToAST(script);
        Assert.That(() => ast.ValidateForExecution(allowWrites: true, allowChangeStreams: true), Throws.Nothing);
    }
}
