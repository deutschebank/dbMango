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
using System.Text.Json.Nodes;
using NUnit.Framework;
using Rms.Risk.Mango.Language;
using Rms.Risk.Mango.Language.AfhEditorAnalysis;
using Rms.Risk.Mango.Language.Ast;
using Rms.Risk.Mango.Pivot.Core.Models;
using Rms.Risk.Mango.Pivot.UI.AggregationEditor;

namespace Tests.Rms.Risk.Mango.PivotUI;

[TestFixture]
internal class AggregationRoundTripTests
{
    public sealed record Example(string Name, string Keyword, string Operator, string Afh, string ParameterAfh);

    public static IEnumerable<Example> Examples()
    {
        yield return new("match", "WHERE", "$match",
            """WHERE desk == "FX" AND (amount > 10 OR active == true)""",
            """WHERE [FILTER] AND (desk == [DESK] OR [FILTER])""");
        yield return new("add", "ADD", "$addFields",
            """ADD amount - (fee + tax) AS Net, concat("a b", "  c") AS Label""",
            """ADD [VALUE] AS Net, [FIELDS], concat("[NOT_A_PARAMETER]", [SUFFIX]) AS Label""");
        yield return new("set", "SET", "$set",
            """SET amount / 2 AS Half, $$ROOT AS Original""",
            """SET [VALUE] AS Half, [FIELDS], $$ROOT AS Original""");
        yield return new("project", "PROJECT", "$project",
            """PROJECT ID { desk AS Desk } (amount) AS amount, $data.value AS Value""",
            """PROJECT ID { [ID_FIELDS] } [FIELDS], [VALUE] AS Value, (amount) AS amount""");
        yield return new("project-exclude", "PROJECT", "$project",
            """PROJECT EXCLUDE temporary, $debug.trace""",
            """DO {"$project":{"temporary":0,[FIELDS]}}""");
        yield return new("group", "GROUP", "$group",
            """GROUP BY desk AS Desk, $trade.book AS Book LET sum(amount) AS Total, addToSet(Type) AS Types""",
            """GROUP BY [KEYS], [VALUE] AS Key LET sum([AMOUNT]) AS Total, [OUTPUT]""");
        yield return new("group-scalar", "GROUP", "$group",
            """GROUP BY desk LET sum(amount) AS Total""",
            """DO {"$group":{"_id":[KEY],"Total":{"$sum":[AMOUNT]}}}""");
        yield return new("sort", "SORT", "$sort",
            """SORT BY desk ASC, $trade.book DESC""",
            """DO {"$sort":{"desk":[ORDER],[SORT_FIELDS]}}""");
        yield return new("limit", "LIMIT", "$limit", "LIMIT 9223372036854775807",
            """DO {"$limit":[LIMIT]}""");
        yield return new("skip", "SKIP", "$skip", "SKIP 0",
            """DO {"$skip":[SKIP]}""");
        yield return new("sample", "SAMPLE", "$sample", "SAMPLE 7",
            """DO {"$sample":{"size":[SIZE]}}""");
        yield return new("count", "COUNT", "$count", "COUNT AS total",
            """DO {"$count":[OUTPUT_NAME]}""");
        yield return new("sort-by-count", "COUNT", "$sortByCount", "COUNT BY concat(desk, book)",
            "COUNT BY [EXPRESSION]");
        yield return new("unset-scalar", "UNSET", "$unset", """UNSET "temporary" """,
            """DO {"$unset":[FIELD]}""");
        yield return new("unset-array", "UNSET", "$unset", "UNSET temporary, $debug.trace",
            """DO {"$unset":["temporary",[FIELD]]}""");
        yield return new("bucket", "BUCKET", "$bucket",
            """BUCKET amount BOUNDARIES 0, 10, 100 DEFAULT "other" LET sum(amount) AS Total""",
            """BUCKET [VALUE] BOUNDARIES 0, 10, 100 DEFAULT "other" LET sum([AMOUNT]) AS Total, [OUTPUT]""");
        yield return new("bucket-auto", "BUCKET", "$bucketAuto",
            """BUCKET AUTO amount BUCKETS 5 GRANULARITY "R5" LET sum(amount) AS Total""",
            """BUCKET AUTO [VALUE] BUCKETS 5 GRANULARITY "R5" LET sum([AMOUNT]) AS Total, [OUTPUT]""");
        yield return new("facet", "FACET", "$facet",
            """FACET items PIPELINE { PROJECT amount LIMIT 2 }, totals PIPELINE { GROUP BY desk LET sum(amount) AS Total }""",
            """FACET items PIPELINE { WHERE [FILTER] PROJECT [FIELDS] }, totals PIPELINE { GROUP BY [KEYS] LET sum([VALUE]) AS Total }""");
        yield return new("join-equivalence", "JOIN", "$lookup",
            """JOIN "prices" AS Prices ON instrument == _id""",
            """JOIN "prices" AS Prices ON instrument == _id LET [VALUE] AS Binding PIPELINE { WHERE [FILTER] }""");
        yield return new("join-correlated", "JOIN", "$lookup",
            """JOIN "prices" AS Prices LET instrument AS Key PIPELINE { WHERE JSON {"$expr":{"$eq":["$_id","$$Key"]}} PROJECT price }""",
            """JOIN "prices" AS Prices LET [BINDINGS] PIPELINE { WHERE [FILTER] PROJECT [FIELDS] }""");
        yield return new("join-collectionless", "JOIN", "$lookup",
            """JOIN AS Local PIPELINE { DOCUMENTS [{"key":1}] }""",
            """JOIN AS Local PIPELINE { DOCUMENTS [DOCUMENTS] }""");
        yield return new("unwind-scalar", "UNWIND", "$unwind", """UNWIND "$items" """,
            """DO {"$unwind":[PATH]}""");
        yield return new("unwind-object", "UNWIND", "$unwind",
            "UNWIND items INDEX position PRESERVE EMPTY false",
            """DO {"$unwind":{"path":[PATH],"includeArrayIndex":[INDEX],"preserveNullAndEmptyArrays":[PRESERVE]}}""");
        yield return new("replace-fields", "REPLACE", "$replaceWith",
            """REPLACE ID { desk AS Desk } amount, $data.value AS Value, 'DN OpeningVega'""",
            """REPLACE ID { [ID_FIELDS] } [FIELDS], [VALUE] AS Value, 'DN OpeningVega'""");
        yield return new("replace-expression", "REPLACE", "$replaceWith", "REPLACE WITH payload",
            "REPLACE WITH [ROOT]");
        yield return new("replace-root", "REPLACE", "$replaceRoot", "REPLACE ROOT WITH payload",
            "REPLACE ROOT WITH [ROOT]");
        yield return new("redact", "REDACT", "$redact",
            """REDACT USING cond(if: active == true, then: $$DESCEND, else: $$PRUNE)""",
            """REDACT USING cond(if: [CONDITION], then: $$DESCEND, else: [ACTION])""");
        yield return new("union-scalar", "UNION", "$unionWith", """UNION WITH "archive" """,
            """DO {"$unionWith":[COLLECTION]}""");
        yield return new("union-nested", "UNION", "$unionWith",
            """UNION WITH "archive" PIPELINE { UNION WITH "older" PIPELINE { LIMIT 1 } SKIP 2 }""",
            """UNION WITH "archive" PIPELINE { UNION WITH "older" PIPELINE { WHERE [FILTER] } PROJECT [FIELDS] }""");
        yield return new("union-documents", "UNION", "$unionWith",
            """UNION WITH PIPELINE { DOCUMENTS [{"key":1}] }""",
            """UNION WITH PIPELINE { DOCUMENTS [DOCUMENTS] }""");
        yield return new("graph", "GRAPH", "$graphLookup",
            """GRAPH JOIN "employees" AS Reports START WITH employeeId CONNECT employeeId TO managerId MAX DEPTH 5 DEPTH AS Depth RESTRICT {"active":true}""",
            """GRAPH JOIN "employees" AS Reports START WITH [START] CONNECT employeeId TO managerId MAX DEPTH 5 RESTRICT {[FILTER]}""");
        yield return new("geo", "GEO", "$geoNear",
            """GEO NEAR {"type":"Point","coordinates":[-0.12,51.5]} DISTANCE AS Distance KEY location MIN 0 MAX 5000 SPHERICAL true QUERY {"active":true}""",
            """GEO NEAR {"type":"Point","coordinates":[[LONGITUDE],[LATITUDE]]} DISTANCE AS Distance QUERY {[FILTER]}""");
        yield return new("densify-full", "DENSIFY", "$densify",
            """DENSIFY COB PARTITION BY Desk STEP 1 UNIT "day" BOUNDS FULL""",
            """DO {"$densify":{"field":[FIELD],"range":{"step":[STEP],"bounds":"full"}}}""");
        yield return new("densify-bounds", "DENSIFY", "$densify",
            "DENSIFY value STEP 0.5 BOUNDS [0, 10]",
            "DENSIFY value STEP 0.5 BOUNDS [[LOWER], [UPPER]]");
        yield return new("fill-fields", "FILL", "$fill",
            "FILL PARTITION FIELDS Desk SORT BY COB ASC OUTPUT { METHOD LINEAR AS price, VALUE 0 AS volume }",
            "FILL PARTITION FIELDS Desk SORT BY COB ASC OUTPUT { METHOD LINEAR AS price, VALUE [VALUE] AS volume }");
        yield return new("fill-expression", "FILL", "$fill",
            "FILL PARTITION BY Desk SORT BY COB DESC OUTPUT { METHOD LOCF AS price }",
            "FILL PARTITION BY [PARTITION] SORT BY COB DESC OUTPUT { VALUE [VALUE] AS price }");
        yield return new("window", "WINDOW", "$setWindowFields",
            """WINDOW PARTITION BY Desk SORT BY COB ASC OUTPUT { sum(amount) AS Total OVER DOCUMENTS [UNBOUNDED, CURRENT], avg(amount) AS Average OVER RANGE [-7, CURRENT] UNIT "day" }""",
            """WINDOW PARTITION BY [PARTITION] SORT BY COB ASC OUTPUT { sum([VALUE]) AS Total OVER DOCUMENTS [UNBOUNDED, CURRENT] }""");
        yield return new("documents-array", "DOCUMENTS", "$documents",
            """DOCUMENTS [{"text":"a  b\nc","array":[1,null,false],"nested":{"value":2}}]""",
            """DOCUMENTS [{"text":"[NOT_A_PARAMETER]","value":[VALUE],[FIELDS]}]""");
        yield return new("documents-expression", "DOCUMENTS", "$documents", "DOCUMENTS $input.documents",
            "DOCUMENTS [DOCUMENTS]");
        yield return new("out-scalar", "OUT", "$out", """OUT TO "dailyTotals" """,
            """DO {"$out":[COLLECTION]}""");
        yield return new("out-timeseries", "OUT", "$out",
            """OUT TO DATABASE "risk" COLLECTION "dailyTotals" TIMESERIES {"timeField":"COB","metaField":"Desk"}""",
            """OUT TO DATABASE "risk" COLLECTION "dailyTotals" TIMESERIES {"timeField":[FIELD],[OPTIONS]}""");
        yield return new("merge-actions", "MERGE", "$merge",
            """MERGE INTO "totals" ON Desk, COB WHEN MATCHED KEEP EXISTING WHEN NOT MATCHED FAIL""",
            """MERGE INTO "totals" ON Desk, COB LET [VALUE] AS NewValue WHEN MATCHED PIPELINE { SET [VALUE] AS Total } WHEN NOT MATCHED DISCARD""");
        yield return new("merge-pipeline", "MERGE", "$merge",
            """MERGE INTO DATABASE "risk" COLLECTION "totals" ON "_id" LET amount AS NewAmount WHEN MATCHED PIPELINE { SET $$NewAmount AS Total } WHEN NOT MATCHED INSERT""",
            """MERGE INTO DATABASE "risk" COLLECTION "totals" ON "_id" LET [BINDINGS] WHEN MATCHED PIPELINE { SET [FIELDS] } WHEN NOT MATCHED INSERT""");
        yield return new("raw-unknown", "DO", "$futureStage",
            """DO {"$futureStage":{"expression":{"$futureOperator":["$value",{"literal":"a  b"}]},"array":[null,true,9223372036854775807]}}""",
            """DO {"$futureStage":{"expression":[EXPRESSION],"array":[[VALUE],{"nested":[VALUE]}],[FIELDS]}}""");
        yield return new("sort-options", "SORT", "$sort", "SORT BY amount DESC OPTIONS {\"desk\":1}",
            "SORT BY amount DESC OPTIONS {[SORT_FIELDS]}");
        yield return new("join-pipeline-parameter", "JOIN", "$lookup",
            """JOIN "prices" AS Prices PIPELINE { LIMIT 1 }""",
            """DO {"$lookup":{"from":"prices","as":"Prices","pipeline":[PIPELINE]}}""");
        yield return new("facet-pipeline-parameter", "FACET", "$facet",
            """FACET items PIPELINE { LIMIT 1 }""",
            """DO {"$facet":{"items":[PIPELINE]}}""");
        yield return new("fill-output-parameter", "FILL", "$fill", "FILL OUTPUT { VALUE 0 AS price }",
            """DO {"$fill":{"output":{[OUTPUT]}}}""");
        yield return new("window-frame-parameter", "WINDOW", "$setWindowFields",
            """WINDOW OUTPUT { sum(amount) AS Total OVER RANGE [-7, CURRENT] UNIT "day" }""",
            """DO {"$setWindowFields":{"output":{"Total":{"$sum":[VALUE],"window":{"range":[[LOWER],[UPPER]],"unit":[UNIT]}}}}}""");
        yield return new("graph-literal-parameters", "GRAPH", "$graphLookup",
            """GRAPH JOIN "employees" AS Reports START WITH employeeId CONNECT employeeId TO managerId""",
            """DO {"$graphLookup":{"from":[COLLECTION],"as":[ALIAS],"startWith":[START],"connectFromField":[FROM_FIELD],"connectToField":[TO_FIELD]}}""");
        yield return new("bucket-boundary-parameters", "BUCKET", "$bucket",
            """BUCKET amount BOUNDARIES 0, 100 DEFAULT "other" """,
            """DO {"$bucket":{"groupBy":[VALUE],"boundaries":[[LOWER],[UPPER]],"default":[DEFAULT]}}""");
        yield return new("search-body-parameter", "SEARCH", "$search",
            """SEARCH {"text":{"query":"risk","path":"name"}}""", """DO {"$search":[BODY]}""");
        foreach (var (operation, keyword) in AstStageRawBody.Keywords)
        {
            var emptyOnly = operation is "$indexStats" or "$changeStreamSplitLargeEvent" or "$shardedDataDistribution";
            var body = emptyOnly ? "{}" : """{"nested":{"text":"a  b","quote":"a\"b"},"array":[null,true,0.5]}""";
            yield return new(operation, keyword.Split(' ')[0], operation,
                operation == "$changeStreamSplitLargeEvent" ? keyword : keyword + " " + body,
                emptyOnly ? $$$"""DO {"{{{operation}}}":{[FIELDS]}}"""
                    : keyword + """ {"nested":{"value":[VALUE],"text":"[NOT_A_PARAMETER]"},[FIELDS]}""");
        }
    }

    public static IEnumerable<TestCaseData> RoundTripCases() =>
        Examples().SelectMany(example => new[] { false, true }.Select(parameters =>
            new TestCaseData(example, parameters)
                .SetName($"RepeatedRoundTrip_{example.Name}_{(parameters ? "parameters" : "concrete")}")));

    [TestCaseSource(nameof(RoundTripCases))]
    public void RepeatedAfhJsonConversionsPreserveOriginal(Example example, bool parameters)
    {
        var source = Script(parameters ? example.ParameterAfh : example.Afh);
        var expected = CanonicalJson(source, AggregationSyntax.Afh);
        Assert.That(expected.AsArray()[0]!.AsObject().Single().Key, Is.EqualTo(example.Operator));
        Assert.That(AggregationTemplate.Names(source), parameters ? Is.Not.Empty : Is.Empty);

        for (var cycle = 1; cycle <= 5; cycle++)
        {
            var json = Convert(source, AggregationSyntax.Afh, AggregationSyntax.Json);
            AssertEquivalent(expected, json, AggregationSyntax.Json, example.Name, cycle);
            source = Convert(json, AggregationSyntax.Json, AggregationSyntax.Afh);
            AssertEquivalent(expected, source, AggregationSyntax.Afh, example.Name, cycle);
        }
    }

    [Test]
    public void RoundTripCasesCoverEveryStageAndRawKeyword()
    {
        var examples = Examples().ToArray();
        Assert.That(examples.Select(example => example.Keyword).Distinct(),
            Is.EquivalentTo(AfhStageCatalog.Stages.Keys));
        var operations = examples.Select(example => example.Operator).ToHashSet();
        Assert.That(AstStageStructured.StageNames.Concat(AstStageRawBody.Keywords.Keys).Except(operations), Is.Empty);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void MixedPipelinePreservesStageOrderAndParameterOccurrences(bool parameters)
    {
        var stages = Examples().Where(example => example.Name is "match" or "add" or "project" or "facet"
            or "join-correlated" or "group" or "replace-fields" or "raw-unknown").ToArray();
        var source = Script(string.Join("\n", stages.Select(example => parameters ? example.ParameterAfh : example.Afh)));
        var expected = CanonicalJson(source, AggregationSyntax.Afh);
        for (var cycle = 1; cycle <= 5; cycle++)
        {
            var json = Convert(source, AggregationSyntax.Afh, AggregationSyntax.Json);
            AssertEquivalent(expected, json, AggregationSyntax.Json, "mixed pipeline", cycle);
            source = Convert(json, AggregationSyntax.Json, AggregationSyntax.Afh);
            AssertEquivalent(expected, source, AggregationSyntax.Afh, "mixed pipeline", cycle);
        }
    }

    private static string Script(string stages) => $"FROM \"round-trip\" PIPELINE {{\n{stages}\n}}";

    private static string Convert(string source, AggregationSyntax syntax, AggregationSyntax target)
    {
        var state = AggregationDocument.Read(source, syntax, "round-trip");
        return AggregationDocument.Export(AggregationDocument.Format(state, target), target);
    }

    private static JsonNode CanonicalJson(string source, AggregationSyntax syntax)
    {
        var template = syntax == AggregationSyntax.Afh ? AggregationTemplate.Afh(source) : AggregationTemplate.Json(source);
        var json = syntax == AggregationSyntax.Afh
            ? LanguageParser.ParseScriptToAST(template.ParsingSource).AsJson()!
            : JsonNode.Parse(template.ParsingSource)!;
        return template.Resolve(json, token => new JsonObject { ["__parameter_" + token[1..^1]] = token });
    }

    private static void AssertEquivalent(JsonNode expected, string source, AggregationSyntax syntax, string name, int cycle)
    {
        var actual = CanonicalJson(source, syntax);
        Assert.That(JsonNode.DeepEquals(actual, expected), Is.True,
            $"{name}, cycle {cycle}, {syntax}\nExpected: {expected.ToJsonString()}\nActual: {actual.ToJsonString()}");
    }
}
