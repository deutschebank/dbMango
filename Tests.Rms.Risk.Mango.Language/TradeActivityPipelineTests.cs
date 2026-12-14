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
internal class TradeActivityPipelineTests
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
        expected[0] = JsonNode.Parse(
            """{ "$match": { "COB": { "$eq": { "$date": "2026-10-29T00:00:00Z" } } } }""");
        expected[1]!["$project"]!["Desk"] = 1;
        expected[1]!["$project"]!["Book"] = 1;

        Assert.Multiple(() =>
        {
            Assert.That(ast.Pipeline!.Children, Has.Count.EqualTo(6));
            Assert.That(result, Has.Count.EqualTo(6));
            Assert.That(afh, Does.Not.Contain("DO "));
            for (var index = 0; index < source.Count; index++)
                Assert.That(JsonNode.DeepEquals(expected[index], result[index]), Is.True,
                    $"Stage {index}: {expected[index]!.ToJsonString()} became {result[index]!.ToJsonString()}");
            Assert.That(result[4]!["$project"]!["TradeActivityImpact"]!["$add"]!.AsArray(),
                Has.Count.EqualTo(16));
            Assert.That(result[5]!["$replaceWith"]!["_id"]!.GetValue<string>(), Is.EqualTo("$_id"));
            Assert.That(source.ToJsonString(), Is.EqualTo(JsonNode.Parse(PipelineJson)!.ToJsonString()));
        });
    }

    private const string PipelineJson = """
        [
          { "$match": { "$and": [{ "COB": { "$date": "2026-10-29T00:00:00Z" } }] } },
          { "$project": {
            "Desk": "$Desk", "Book": "$Book",
            "data": { "$objectToArray": "$TaAttributionByStructureId" }
          } },
          { "$unwind": { "path": "$data" } },
          { "$group": {
            "_id": { "Desk": "$Desk", "Book": "$Book", "TAStructureID": "$data.k" },
            "TA New": { "$sum": { "$ifNull": ["$data.v.New.Value", 0.0] } },
            "TA Economic": { "$sum": { "$ifNull": ["$data.v.Economic.Value", 0.0] } },
            "TA Expired": { "$sum": { "$ifNull": ["$data.v.Expired.Value", 0.0] } },
            "TA Exercised": { "$sum": { "$ifNull": ["$data.v.Exercised.Value", 0.0] } },
            "TA CancelCorrect": { "$sum": { "$ifNull": ["$data.v.CancelCorrect.Value", 0.0] } },
            "TA Roll": { "$sum": { "$ifNull": ["$data.v.Roll.Value", 0.0] } },
            "TA Funding": { "$sum": { "$ifNull": ["$data.v.Funding.Value", 0.0] } },
            "TA FundingName": { "$sum": { "$ifNull": ["$data.v.FundingName.Value", 0.0] } },
            "TA Markup": { "$sum": { "$ifNull": ["$data.v.Markup.Value", 0.0] } },
            "TA Fixed": { "$sum": { "$ifNull": ["$data.v.Fixed.Value", 0.0] } },
            "TA Unwound": { "$sum": { "$ifNull": ["$data.v.Unwound.Value", 0.0] } },
            "TA NonEconomic": { "$sum": { "$ifNull": ["$data.v.NonEconomic.Value", 0.0] } },
            "TA ProfRem": { "$sum": { "$ifNull": ["$data.v.ProfRem.Value", 0.0] } },
            "TA BmfRoll": { "$sum": { "$ifNull": ["$data.v.BmfRoll.Value", 0.0] } },
            "TA CouponPaid": { "$sum": { "$ifNull": ["$data.v.CouponPaid.Value", 0.0] } },
            "TA Unexplained": { "$sum": { "$ifNull": ["$data.v.Unexplained.Value", 0.0] } }
          } },
          { "$project": {
            "_id": 1,
            "TradeActivityImpact": { "$add": [
              "$TA New", "$TA Economic", "$TA Expired", "$TA Exercised", "$TA CancelCorrect",
              "$TA Roll", "$TA Funding", "$TA FundingName", "$TA Markup", "$TA Fixed",
              "$TA Unwound", "$TA NonEconomic", "$TA ProfRem", "$TA BmfRoll",
              "$TA CouponPaid", "$TA Unexplained"
            ] },
            "TA New": 1, "TA Economic": 1, "TA Expired": 1, "TA Exercised": 1,
            "TA CancelCorrect": 1, "TA Roll": 1, "TA Funding": 1, "TA FundingName": 1,
            "TA Markup": 1, "TA Fixed": 1, "TA Unwound": 1, "TA NonEconomic": 1,
            "TA ProfRem": 1, "TA BmfRoll": 1, "TA CouponPaid": 1, "TA Unexplained": 1
          } },
          { "$replaceWith": {
            "_id": "$_id", "TradeActivityImpact": "$TradeActivityImpact",
            "TA New": "$TA New", "TA Economic": "$TA Economic", "TA Expired": "$TA Expired",
            "TA Exercised": "$TA Exercised", "TA CancelCorrect": "$TA CancelCorrect",
            "TA Roll": "$TA Roll", "TA Funding": "$TA Funding", "TA FundingName": "$TA FundingName",
            "TA Markup": "$TA Markup", "TA Fixed": "$TA Fixed", "TA Unwound": "$TA Unwound",
            "TA NonEconomic": "$TA NonEconomic", "TA ProfRem": "$TA ProfRem", "TA BmfRoll": "$TA BmfRoll",
            "TA CouponPaid": "$TA CouponPaid", "TA Unexplained": "$TA Unexplained"
          } }
        ]
        """;
}
