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
internal class VegaPipelineTests
{
    [TestCase(false)]
    [TestCase(true)]
    public void FullPipelineConvertsToAfhAndBack(bool useJsonArray)
    {
        var source = JsonNode.Parse(PipelineJson)!.AsArray();
        var ast = useJsonArray
            ? LanguageParser.ParseAggregationJsonToAST("PnL", source)
            : LanguageParser.ParseAggregationJsonToAST("PnL", PipelineJson);

        var afh = ast.AsText();
        var reparsed = LanguageParser.ParseScriptToAST(afh);
        var result = reparsed.Pipeline!.AsJson()!.AsArray();
        var expected = source.DeepClone().AsArray();
        // AFH removes the single-item AND and uses an explicit equality for dates.
        expected[0] = JsonNode.Parse(
            """{ "$match": { "COB": { "$eq": { "$date": "2026-10-29T00:00:00Z" } } } }""");
        foreach (var stage in expected.OfType<JsonObject>())
        {
            if (stage["$project"] is not JsonObject project)
                continue;

            // Self-referencing projections are represented as inclusion flags.
            foreach (var field in project.ToList())
            {
                if (field.Value is JsonValue value &&
                    value.TryGetValue<string>(out var reference) && reference == $"${field.Key}")
                    project[field.Key] = 1;
            }
        }

        Assert.Multiple(() =>
        {
            Assert.That(ast.Pipeline!.Children, Has.Count.EqualTo(source.Count));
            Assert.That(result, Has.Count.EqualTo(source.Count));
            for (var index = 0; index < source.Count; index++)
            {
                Assert.That(JsonNode.DeepEquals(expected[index], result[index]), Is.True,
                    $"Stage {index}: {expected[index]!.ToJsonString()} became {result[index]!.ToJsonString()}");
            }
            Assert.That(JsonNode.DeepEquals(source[1], result[1]), Is.True,
                "The empty-object comparison must not become an existence test.");
            Assert.That(JsonNode.DeepEquals(source[21], result[21]), Is.True,
                "The accumulator must retain the Name expression and Value field.");
            Assert.That(JsonNode.DeepEquals(source[26], result[26]), Is.True,
                "All replacement fields, including names with spaces, must survive.");
            Assert.That(source.ToJsonString(), Is.EqualTo(JsonNode.Parse(PipelineJson)!.ToJsonString()),
                "Parsing must not mutate the supplied JSON.");
        });
    }

    private const string PipelineJson = """
        [
          { "$match": { "$and": [{ "COB": { "$date": "2026-10-29T00:00:00Z" } }] } },
          { "$match": { "VegaDetails.VegaImpact": { "$gt": {} } } },
          { "$project": {
            "HedgeLVSVInstruments": 1,
            "VegaDetails.OpeningVega": "$VegaDetails.OpeningVega",
            "VegaDetails.ClosingVega": "$VegaDetails.ClosingVega",
            "VegaDetails.VegaImpact": "$VegaDetails.VegaImpact",
            "VegaDetails.Vega2ndOrderImpact": "$VegaDetails.Vega2ndOrderImpact",
            "CurvePrefix": { "$concat": [
              { "$dateToString": { "format": "%Y%m%d", "date": "$COB" } }, "-",
              { "$toString": "$OpeningVolRateSetId" }, "-",
              { "$toString": "$ClosingVolRateSetId" }, "-", "$Layer", "-Vol-"
            ] }
          } },
          { "$project": { "CurvePrefix": 1, "VegaDetails": { "$objectToArray": "$VegaDetails" } } },
          { "$unwind": { "path": "$VegaDetails" } },
          { "$project": {
            "CurvePrefix": 1, "Type": "$VegaDetails.k", "Data": { "$objectToArray": "$VegaDetails.v" }
          } },
          { "$unwind": { "path": "$Data" } },
          { "$match": { "$or": [
            { "Type": "OpeningVega" }, { "Type": "VegaImpact" }, { "Type": "Vega2ndOrderImpact" }
          ] } },
          { "$project": {
            "CurvePrefix": { "$concat": ["$CurvePrefix", "$Data.v.CcyPair", "-"] },
            "Type": 1, "CcyPair": "$Data.v.CcyPair", "Data": { "$objectToArray": "$Data.v.Data" }
          } },
          { "$unwind": { "path": "$Data", "includeArrayIndex": "Order" } },
          { "$project": {
            "CurvePrefix": 1, "CcyPair": 1, "Tenor": "$Data.k", "Order": 1, "Type": 1,
            "Data": { "$objectToArray": "$Data.v" }
          } },
          { "$unwind": { "path": "$Data" } },
          { "$project": {
            "CurvePrefix": 1,
            "CurveKey": { "$concat": ["$CurvePrefix", "$Tenor", "-", "$Data.k"] },
            "CcyPair": 1, "Type": 1, "Tenor": 1, "Order": 1, "Delta": "$Data.k", "Value": "$Data.v"
          } },
          { "$match": { "$or": [
            { "Delta": "10RR" }, { "Delta": "10FLY" }, { "Delta": "25RR" }, { "Delta": "25FLY" },
            { "Delta": "10C" }, { "Delta": "10P" }, { "Delta": "25C" }, { "Delta": "25P" }, { "Delta": "DN" }
          ] } },
          { "$group": {
            "_id": {
              "CurvePrefix": "$CurvePrefix", "CcyPair": "$CcyPair", "Type": "$Type",
              "Tenor": "$Tenor", "Delta": "$Delta", "CurveKey": "$CurveKey"
            },
            "Order": { "$max": "$Order" }, "Value": { "$sum": "$Value" }
          } },
          { "$lookup": {
            "from": "PnL-Market", "localField": "_id.CurveKey", "foreignField": "_id", "as": "Market"
          } },
          { "$unwind": { "path": "$Market" } },
          { "$addFields": {
            "_id.Order": "$Order",
            "_id.Data": [
              { "k": "OpeningCurve", "v": "$Market.Opening" },
              { "k": "CurveMove", "v": "$Market.Move" },
              { "k": "Value", "v": "$Value" }
            ]
          } },
          { "$replaceRoot": { "newRoot": "$_id" } },
          { "$unwind": { "path": "$Data" } },
          { "$project": {
            "CurvePrefix": 1, "CcyPair": 1, "Tenor": 1, "Order": 1, "Delta": 1,
            "Type": { "$cond": {
              "if": { "$or": [{ "$eq": ["$Data.k", "OpeningCurve"] }, { "$eq": ["$Data.k", "CurveMove"] }] },
              "then": "$Data.k", "else": "$Type"
            } },
            "Value": "$Data.v"
          } },
          { "$group": {
            "_id": { "CurvePrefix": "$CurvePrefix", "CcyPair": "$CcyPair", "Tenor": "$Tenor" },
            "Order": { "$max": "$Order" },
            "Items": { "$addToSet": { "Name": { "$concat": ["$Delta", " ", "$Type"] }, "Value": "$Value" } }
          } },
          { "$project": {
            "_id": 1, "Order": 1,
            "tmp": { "$arrayToObject": { "$zip": { "inputs": ["$Items.Name", "$Items.Value"] } } }
          } },
          { "$addFields": { "tmp._id": "$_id", "tmp.Order": "$Order" } },
          { "$replaceRoot": { "newRoot": "$tmp" } },
          { "$match": { "$and": [
            { "DN OpeningVega": { "$ne": null } }, { "DN OpeningVega": { "$ne": null } }
          ] } },
          { "$replaceWith": {
            "_id": { "CcyPair": "$_id.CcyPair", "Tenor": "$_id.Tenor" },
            "Order": "$Order",
            "DN OpeningCurve": "$DN OpeningCurve",
            "10RR OpeningCurve": "$10RR OpeningCurve",
            "25RR OpeningCurve": "$25RR OpeningCurve",
            "10FLY OpeningCurve": "$10FLY OpeningCurve",
            "25FLY OpeningCurve": "$25FLY OpeningCurve",
            "25P OpeningCurve": "$25P OpeningCurve",
            "10P OpeningCurve": "$10P OpeningCurve",
            "10C OpeningCurve": "$10C OpeningCurve",
            "25C OpeningCurve": "$25C OpeningCurve",
            "DN CurveMove": "$DN CurveMove",
            "10RR CurveMove": "$10RR CurveMove",
            "25RR CurveMove": "$25RR CurveMove",
            "10FLY CurveMove": "$10FLY CurveMove",
            "25FLY CurveMove": "$25FLY CurveMove",
            "25P CurveMove": "$25P CurveMove",
            "10P CurveMove": "$10P CurveMove",
            "10C CurveMove": "$10C CurveMove",
            "25C CurveMove": "$25C CurveMove",
            "DN OpeningVega": "$DN OpeningVega",
            "10RR OpeningVega": "$10RR OpeningVega",
            "25RR OpeningVega": "$25RR OpeningVega",
            "10FLY OpeningVega": "$10FLY OpeningVega",
            "25FLY OpeningVega": "$25FLY OpeningVega",
            "25P OpeningVega": "$25P OpeningVega",
            "10P OpeningVega": "$10P OpeningVega",
            "10C OpeningVega": "$10C OpeningVega",
            "25C OpeningVega": "$25C OpeningVega",
            "DN VegaImpact": "$DN VegaImpact",
            "10RR VegaImpact": "$10RR VegaImpact",
            "25RR VegaImpact": "$25RR VegaImpact",
            "10FLY VegaImpact": "$10FLY VegaImpact",
            "25FLY VegaImpact": "$25FLY VegaImpact",
            "25P VegaImpact": "$25P VegaImpact",
            "10P VegaImpact": "$10P VegaImpact",
            "10C VegaImpact": "$10C VegaImpact",
            "25C VegaImpact": "$25C VegaImpact",
            "DN Vega2ndOrderImpact": "$DN Vega2ndOrderImpact",
            "10RR Vega2ndOrderImpact": "$10RR Vega2ndOrderImpact",
            "25RR Vega2ndOrderImpact": "$25RR Vega2ndOrderImpact",
            "10FLY Vega2ndOrderImpact": "$10FLY Vega2ndOrderImpact",
            "25FLY Vega2ndOrderImpact": "$25FLY Vega2ndOrderImpact",
            "25P Vega2ndOrderImpact": "$25P Vega2ndOrderImpact",
            "10P Vega2ndOrderImpact": "$10P Vega2ndOrderImpact",
            "10C Vega2ndOrderImpact": "$10C Vega2ndOrderImpact",
            "25C Vega2ndOrderImpact": "$25C Vega2ndOrderImpact"
          } },
          { "$sort": { "_id.CcyPair": 1, "Order": 1 } },
          { "$project": { "Order": 0 } }
        ]
        """;
}
