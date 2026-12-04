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
using Rms.Risk.Mango.Language.AfhEditorAnalysis;

namespace Tests.Rms.Risk.Mango.Language;

[TestFixture]
internal class NewStageConversionTests
{
    public sealed record Example(string Name, string Afh, string Json, Action<AstStage> CheckAst)
    {
        public override string ToString() => Name;
    }

    public static IEnumerable<Example> Examples()
    {
        yield return Scalar("limit", "LIMIT 9223372036854775807", """{"$limit":9223372036854775807}""", ScalarStageKind.Limit, long.MaxValue);
        yield return Scalar("skip", "SKIP 0", """{"$skip":0}""", ScalarStageKind.Skip, 0);
        yield return Scalar("sample", "SAMPLE 5", """{"$sample":{"size":5}}""", ScalarStageKind.Sample, 5);
        yield return new("count", "COUNT AS total", """{"$count":"total"}""", stage =>
        {
            Assert.That(stage, Is.TypeOf<AstStageScalar>());
            var count = (AstStageScalar)stage;
            Assert.That(count.Kind, Is.EqualTo(ScalarStageKind.Count));
            Assert.That(count.OutputName, Is.EqualTo("total"));
        });
        yield return Expression("sortByCount", "COUNT BY Desk", """{"$sortByCount":"$Desk"}""", ExpressionStageKind.SortByCount, "Desk");
        yield return Expression("contextualKeyword", "COUNT BY COUNT", """{"$sortByCount":"$COUNT"}""", ExpressionStageKind.SortByCount, "COUNT");
        yield return new("countArithmetic", "COUNT BY amount - (fee + tax)",
            """{"$sortByCount":{"$subtract":["$amount",{"$add":["$fee","$tax"]}]}}""", stage =>
        {
            Assert.That(stage, Is.TypeOf<AstStageExpression>());
            var count = (AstStageExpression)stage;
            Assert.That(count.Kind, Is.EqualTo(ExpressionStageKind.SortByCount));
            Assert.That(count.Expression, Is.TypeOf<AstExpressionOperation>());
            var operation = (AstExpressionOperation)count.Expression;
            Assert.That(operation.Operator, Is.EqualTo(AstExpressionOperation.OperationType.MINUS));
            Assert.That(operation.Args, Has.Count.EqualTo(2));
            Assert.That(operation.Args[1], Is.TypeOf<AstExpressionBrackets>());
            Assert.That(((AstExpressionOperation)((AstExpressionBrackets)operation.Args[1]).Expression).Operator,
                Is.EqualTo(AstExpressionOperation.OperationType.PLUS));
        });
        yield return new("setInteger", "SET\n  9223372036854775807 AS COUNT",
            """{"$set":{"COUNT":9223372036854775807}}""", stage =>
        {
            Assert.That(stage, Is.TypeOf<AstStageAddFields>());
            var set = (AstStageAddFields)stage;
            Assert.That(set.IsSet, Is.True);
            Assert.That(set.Fields, Has.Count.EqualTo(1));
            var field = (AstLetExpression)set.Fields[0];
            Assert.That(field.Name, Is.EqualTo("COUNT"));
            Assert.That(field.Expression, Is.TypeOf<AstExpressionNumber>());
            Assert.That(((AstExpressionNumber)field.Expression).LongValue, Is.EqualTo(long.MaxValue));
        });
        yield return new("unwindScalar", """UNWIND "$items" """.TrimEnd(), """{"$unwind":"$items"}""", stage =>
        {
            Assert.That(stage, Is.TypeOf<AstStageUnwind>());
            var unwind = (AstStageUnwind)stage;
            Assert.That(unwind.Name, Is.EqualTo("items"));
            Assert.That(unwind.UseStringBody, Is.True);
            Assert.That(unwind.Index, Is.Null.Or.Empty);
            Assert.That(unwind.PreserveNullAndEmptyArrays, Is.Null);
        });
        yield return Expression("replaceRoot", "REPLACE ROOT WITH payload", """{"$replaceRoot":{"newRoot":"$payload"}}""", ExpressionStageKind.ReplaceRoot, "payload");
        yield return Expression("replaceWith", "REPLACE WITH payload", """{"$replaceWith":"$payload"}""", ExpressionStageKind.ReplaceWith, "payload");
        yield return new("redact", "REDACT USING $$DESCEND", """{"$redact":"$$DESCEND"}""", stage =>
        {
            Assert.That(stage, Is.TypeOf<AstStageExpression>());
            var redact = (AstStageExpression)stage;
            Assert.That(redact.Kind, Is.EqualTo(ExpressionStageKind.Redact));
            Assert.That(redact.Expression, Is.TypeOf<AstExpressionSystemVariable>());
            Assert.That(((AstExpressionSystemVariable)redact.Expression).Name, Is.EqualTo("DESCEND"));
        });
        yield return Unset("unsetArray", "UNSET temporary, $debug.trace", """{"$unset":["temporary","debug.trace"]}""", true, ["temporary", "debug.trace"]);
        yield return Unset("unsetScalar", """UNSET "temporary" """.TrimEnd(), """{"$unset":"temporary"}""", false, ["temporary"]);
        yield return new("set", "SET\n  amount AS total", """{"$set":{"total":"$amount"}}""", stage =>
        {
            Assert.That(stage, Is.TypeOf<AstStageAddFields>());
            var set = (AstStageAddFields)stage;
            Assert.That(set.IsSet, Is.True);
            Assert.That(set.Fields, Has.Count.EqualTo(1));
            var field = (AstLetExpression)set.Fields[0];
            Assert.That(field.Name, Is.EqualTo("total"));
            Assert.That(field.Expression, Is.TypeOf<AstExpressionVariable>());
            Assert.That(((AstExpressionVariable)field.Expression).Name, Is.EqualTo("amount"));
        });
        var rawKeywords = new (string Name, string Keyword)[]
        {
            ("$search", "SEARCH"), ("$searchMeta", "SEARCH META"), ("$vectorSearch", "VECTOR SEARCH"),
            ("$rankFusion", "RANK FUSION"), ("$score", "SCORE"), ("$scoreFusion", "SCORE FUSION"),
            ("$changeStream", "CHANGE STREAM"), ("$changeStreamSplitLargeEvent", "SPLIT LARGE EVENTS"),
            ("$collStats", "INSPECT COLLECTION"), ("$indexStats", "INSPECT INDEXES"),
            ("$planCacheStats", "INSPECT PLAN CACHE"), ("$currentOp", "INSPECT OPERATIONS"),
            ("$listSessions", "INSPECT SESSIONS"), ("$listLocalSessions", "INSPECT LOCAL SESSIONS"),
            ("$listSearchIndexes", "INSPECT SEARCH INDEXES"), ("$listClusterCatalog", "INSPECT CLUSTER CATALOG"),
            ("$listSampledQueries", "INSPECT SAMPLED QUERIES"), ("$querySettings", "INSPECT QUERY SETTINGS"),
            ("$queryStats", "INSPECT QUERY STATS"), ("$shardedDataDistribution", "INSPECT SHARDED DISTRIBUTION")
        };
        foreach (var (name, keyword) in rawKeywords)
        {
            var empty = name is "$indexStats" or "$changeStreamSplitLargeEvent" or "$shardedDataDistribution";
            var body = empty ? "{}" : """{"nested":{"literal":"$$ROOT","quoted":"a\"b"},"large":9223372036854775807,"items":[null,0.5]}""";
            var afh = name == "$changeStreamSplitLargeEvent" ? keyword : $"{keyword} {body.Replace("\\\"", "\\u0022")}";
            var json = $$"""{"{{name}}":{{body}}}""";
            yield return new(name, afh, json, stage =>
            {
                Assert.That(stage, Is.TypeOf<AstStageRawBody>());
                var raw = (AstStageRawBody)stage;
                Assert.That(raw.StageName, Is.EqualTo(name));
                Assert.That(raw.Keyword, Is.EqualTo(keyword));
                Assert.That(JsonNode.DeepEquals(raw.Body, JsonNode.Parse(body)), Is.True);
                var copy = raw.Body;
                copy["mutated"] = true;
                Assert.That(raw.Body.ContainsKey("mutated"), Is.False);
            });
        }
        yield return Structured("unionScalar", "UNION WITH \"archive\"", "$unionWith", "\"archive\"");
        yield return Structured("unionPipeline", "UNION WITH \"archive\" PIPELINE {\n  LIMIT 5\n}", "$unionWith",
            """{"coll":"archive","pipeline":[{"$limit":5}]}""");
        yield return Structured("unionEmpty", "UNION WITH \"archive\" PIPELINE {\n}", "$unionWith",
            """{"coll":"archive","pipeline":[]}""");
        yield return Structured("unionNested",
            "UNION WITH \"archive\" PIPELINE {\n  UNION WITH \"older\" PIPELINE {\n    LIMIT 1\n  }\n  SKIP 2\n}",
            "$unionWith", """{"coll":"archive","pipeline":[{"$unionWith":{"coll":"older","pipeline":[{"$limit":1}]}},{"$skip":2}]}""");
        yield return Structured("unionDocuments", "UNION WITH PIPELINE {\n  DOCUMENTS [{\"x\":1}]\n}", "$unionWith", """{"pipeline":[{"$documents":[{"x":1}]}]}""");
        yield return Structured("graph", """GRAPH JOIN "employees" AS reports START WITH employeeId CONNECT employeeId TO managerId MAX DEPTH 5 DEPTH AS depth RESTRICT {"active":true}""",
            "$graphLookup", """{"from":"employees","as":"reports","startWith":"$employeeId","connectFromField":"employeeId","connectToField":"managerId","maxDepth":5,"depthField":"depth","restrictSearchWithMatch":{"active":true}}""");
        yield return Structured("geo", """GEO NEAR {"type":"Point","coordinates":[-0.12,51.5]} DISTANCE AS distance KEY location MIN 0 MAX 5000 SPHERICAL true QUERY {"active":true}""",
            "$geoNear", """{"near":{"type":"Point","coordinates":[-0.12,51.5]},"distanceField":"distance","key":"location","minDistance":0,"maxDistance":5000,"spherical":true,"query":{"active":true}}""");
        yield return Structured("densify", """DENSIFY COB PARTITION BY Desk STEP 1 UNIT "day" BOUNDS FULL""",
            "$densify", """{"field":"COB","partitionByFields":["Desk"],"range":{"step":1,"unit":"day","bounds":"full"}}""");
        yield return Structured("densifyBounds", "DENSIFY value STEP 0.5 BOUNDS [0, 10]",
            "$densify", """{"field":"value","range":{"step":0.5,"bounds":[0,10]}}""");
        yield return Structured("fill", "FILL PARTITION FIELDS Desk SORT BY COB ASC OUTPUT { METHOD LINEAR AS price, VALUE 0 AS volume }",
            "$fill", """{"partitionByFields":["Desk"],"sortBy":{"COB":1},"output":{"price":{"method":"linear"},"volume":{"value":0}}}""");
        yield return Structured("fillPartition", "FILL PARTITION BY Desk SORT BY COB DESC OUTPUT { METHOD LOCF AS price }",
            "$fill", """{"partitionBy":"$Desk","sortBy":{"COB":-1},"output":{"price":{"method":"locf"}}}""");
        yield return Structured("window", "WINDOW PARTITION BY Desk SORT BY COB ASC OUTPUT { sum( amount ) AS runningTotal OVER DOCUMENTS [UNBOUNDED, CURRENT], avg( amount ) AS recentAverage OVER RANGE [-7, CURRENT] UNIT \"day\" }",
            "$setWindowFields", """{"partitionBy":"$Desk","sortBy":{"COB":1},"output":{"runningTotal":{"$sum":"$amount","window":{"documents":["unbounded","current"]}},"recentAverage":{"$avg":"$amount","window":{"range":[-7,"current"],"unit":"day"}}}}""");
        yield return Structured("documents", """DOCUMENTS [{"Desk":"FX","amount":10}]""", "$documents",
            """[{"Desk":"FX","amount":10}]""");
        yield return Structured("out", "OUT TO \"dailyTotals\"", "$out", "\"dailyTotals\"");
        yield return Structured("outQualified", """OUT TO DATABASE "risk" COLLECTION "dailyTotals" TIMESERIES {"timeField":"COB"}""",
            "$out", """{"db":"risk","coll":"dailyTotals","timeseries":{"timeField":"COB"}}""");
        yield return Structured("merge", """MERGE INTO "dailyTotals" ON Desk, COB WHEN MATCHED MERGE WHEN NOT MATCHED INSERT""",
            "$merge", """{"into":"dailyTotals","on":["Desk","COB"],"whenMatched":"merge","whenNotMatched":"insert"}""");
        yield return Structured("mergeUpdate", "MERGE INTO \"dailyTotals\" ON \"_id\" LET amount AS newAmount WHEN MATCHED PIPELINE {\n  SET\n    $$newAmount AS total\n} WHEN NOT MATCHED DISCARD", "$merge",
            """{"into":"dailyTotals","on":"_id","let":{"newAmount":"$amount"},"whenMatched":[{"$set":{"total":"$$newAmount"}}],"whenNotMatched":"discard"}""");
        yield return new("unwindPreserve", "UNWIND data INDEX row PRESERVE EMPTY false",
            """{"$unwind":{"path":"$data","includeArrayIndex":"row","preserveNullAndEmptyArrays":false}}""", stage =>
            {
                Assert.That(stage, Is.TypeOf<AstStageUnwind>());
                var unwind = (AstStageUnwind)stage;
                Assert.That(unwind.Name, Is.EqualTo("data"));
                Assert.That(unwind.Index, Is.EqualTo("row"));
                Assert.That(unwind.PreserveNullAndEmptyArrays, Is.False);
            });
        yield return new("joinPipelineOnly", "JOIN \"prices\" AS prices\n  PIPELINE {\n    LIMIT 1\n  }",
            """{"$lookup":{"from":"prices","as":"prices","pipeline":[{"$limit":1}]}}""", stage =>
            {
                Assert.That(stage, Is.TypeOf<AstStageJoin>());
                var join = (AstStageJoin)stage;
                Assert.That(join.Collection, Is.EqualTo("prices"));
                Assert.That(join.AsField, Is.EqualTo("prices"));
                Assert.That(join.On, Is.Empty);
                Assert.That(join.Pipeline!.Stages, Has.Count.EqualTo(1));
                Assert.That(((AstStageScalar)join.Pipeline.Stages[0]).Amount, Is.EqualTo(1));
            });
    }

    private static Example Structured(string name, string afh, string stageName, string body) =>
        new(name, afh, $$"""{"{{stageName}}":{{body}}}""", stage =>
        {
            Assert.That(stage, Is.TypeOf<AstStageStructured>());
            var structured = (AstStageStructured)stage;
            Assert.That(structured.StageName, Is.EqualTo(stageName));
            Assert.That(JsonNode.DeepEquals(structured.Body, JsonNode.Parse(body)), Is.True);
            Assert.That(structured.Children, Is.Empty);
        });

    private static Example Scalar(string name, string afh, string json, ScalarStageKind kind, long amount) =>
        new(name, afh, json, stage =>
        {
            Assert.That(stage, Is.TypeOf<AstStageScalar>());
            Assert.That(((AstStageScalar)stage).Kind, Is.EqualTo(kind));
            Assert.That(((AstStageScalar)stage).Amount, Is.EqualTo(amount));
        });

    private static Example Expression(string name, string afh, string json, ExpressionStageKind kind, string variable) =>
        new(name, afh, json, stage =>
        {
            Assert.That(stage, Is.TypeOf<AstStageExpression>());
            var expression = (AstStageExpression)stage;
            Assert.That(expression.Kind, Is.EqualTo(kind));
            Assert.That(expression.Expression, Is.TypeOf<AstExpressionVariable>());
            Assert.That(((AstExpressionVariable)expression.Expression).Name, Is.EqualTo(variable));
        });

    private static Example Unset(string name, string afh, string json, bool array, string[] fields) =>
        new(name, afh, json, stage =>
        {
            Assert.That(stage, Is.TypeOf<AstStageUnset>());
            Assert.That(((AstStageUnset)stage).UseArray, Is.EqualTo(array));
            Assert.That(((AstStageUnset)stage).Fields, Is.EqualTo(fields));
        });

    private static string Script(Example example) =>
        $"FROM \"collection\" PIPELINE {{\n  {example.Afh.Replace("\n", "\n  ")}\n}}\n";

    private static string Pipeline(Example example) => $"[{example.Json}]";
    private static string Normalize(string text) => text.Replace("\r", "");

    [TestCaseSource(nameof(Examples))]
    public void AfhToAstChecksStructure(Example example)
    {
        var ast = LanguageParser.ParseScriptToAST(Script(example));
        Assert.That(ast.Collection, Is.EqualTo("collection"));
        Assert.That(ast.Pipeline!.Stages, Has.Count.EqualTo(1));
        example.CheckAst(ast.Pipeline.Stages[0]);
    }

    [TestCaseSource(nameof(Examples))]
    public void JsonToAstChecksStructure(Example example)
    {
        var ast = LanguageParser.ParseAggregationJsonToAST("collection", Pipeline(example));
        Assert.That(ast.Collection, Is.EqualTo("collection"));
        Assert.That(ast.Pipeline!.Stages, Has.Count.EqualTo(1));
        example.CheckAst(ast.Pipeline.Stages[0]);
    }

    [TestCaseSource(nameof(Examples))]
    public void JsonArrayToAstChecksStructureAndOwnership(Example example)
    {
        var input = JsonNode.Parse(Pipeline(example))!.AsArray();
        var ast = LanguageParser.ParseAggregationJsonToAST("collection", input);
        Assert.That(ast.Pipeline!.Stages, Has.Count.EqualTo(1));
        example.CheckAst(ast.Pipeline.Stages[0]);
        var first = ast.AsJson();
        var second = ast.AsJson();
        Assert.That(JsonNode.DeepEquals(first, second), Is.True);
        Assert.That(JsonNode.DeepEquals(input, JsonNode.Parse(Pipeline(example))), Is.True);
    }

    [TestCaseSource(nameof(Examples))]
    public void AfhToJsonChecksJson(Example example)
    {
        var result = LanguageParser.ParseScriptToAST(Script(example)).AsJson();
        Assert.That(JsonNode.DeepEquals(result, JsonNode.Parse(Pipeline(example))), Is.True, result?.ToJsonString());
    }

    [TestCaseSource(nameof(Examples))]
    public void JsonToAfhChecksAfh(Example example)
    {
        var result = LanguageParser.ParseAggregationJsonToAST("collection", Pipeline(example)).AsText();
        Assert.That(Normalize(result), Is.EqualTo(Script(example)));
    }

    [TestCaseSource(nameof(Examples))]
    public void JsonToAfhToJsonChecksJson(Example example)
    {
        var expected = JsonNode.Parse(Pipeline(example));
        var json = Pipeline(example);
        for (var cycle = 1; cycle <= 5; cycle++)
        {
            var afh = LanguageParser.ParseAggregationJsonToAST("collection", json).AsText();
            var result = LanguageParser.ParseScriptToAST(afh).AsJson()!;
            Assert.That(JsonNode.DeepEquals(result, expected), Is.True, $"Cycle {cycle}: {result.ToJsonString()}");
            json = result.ToJsonString();
        }
    }

    [TestCaseSource(nameof(Examples))]
    public void AfhToJsonToAfhChecksAfh(Example example)
    {
        var afh = Script(example);
        for (var cycle = 1; cycle <= 5; cycle++)
        {
            var json = LanguageParser.ParseScriptToAST(afh).AsJson()!.AsArray();
            afh = LanguageParser.ParseAggregationJsonToAST("collection", json).AsText();
            Assert.That(Normalize(afh), Is.EqualTo(Script(example)), $"Cycle {cycle}");
        }
    }

    [TestCaseSource(nameof(Examples))]
    public void EditorRecognizesStage(Example example)
    {
        var analyzer = AfhEditorAnalyzerFactory.CreateAnalyzer();
        var result = analyzer.Analyze(Script(example), 1, 2);
        Assert.That(result.IsValid, Is.True);
        Assert.That(result.CurrentStage.StageKeyword, Is.EqualTo(example.Afh.Split(' ', '\n')[0]));
        Assert.That(result.CurrentStage.StageMetadata, Is.Not.Null);
    }
}
