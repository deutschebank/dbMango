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
using MongoDB.Bson;
using Rms.Risk.Mango.Pivot.UI.Explain;

namespace Tests.Rms.Risk.Mango.PivotUI;

[TestFixture]
internal class ExplainPlanParserTests
{
    [Test]
    public void TryParse_ReturnsNull_ForUnknownDocument()
    {
        Assert.That(ExplainPlanParser.TryParse(new BsonDocument("a", 1)), Is.Null);
        Assert.That(ExplainPlanParser.TryParse(null), Is.Null);
    }

    [Test]
    public void TryParse_FindCollScan_ReportsCollectionScan()
    {
        var doc = BsonDocument.Parse("""
        {
          queryPlanner: { namespace: "db.c", winningPlan: { stage: "COLLSCAN", direction: "forward" } },
          executionStats: { executionTimeMillis: 50, totalKeysExamined: 0, totalDocsExamined: 500000, nReturned: 10,
            executionStages: { stage: "COLLSCAN", nReturned: 10, executionTimeMillisEstimate: 40, docsExamined: 500000 } }
        }
        """);

        var plan = ExplainPlanParser.TryParse(doc);

        Assert.That(plan, Is.Not.Null);
        Assert.That(plan!.HasStats, Is.True);
        Assert.That(plan.Namespace, Is.EqualTo("db.c"));
        Assert.That(plan.Findings.Any(x => x.Title == "Collection scan" && x.Severity == PlanSeverity.Bad), Is.True);
    }

    [Test]
    public void TryParse_UnboundedIndexAndUnwind_AreReported()
    {
        var doc = BsonDocument.Parse("""
        {
          shards: {
            s1: { host: "h1", stages: [
              { $cursor: { queryPlanner: { namespace: "db.c", winningPlan: { stage: "IXSCAN", indexName: "ix", direction: "forward",
                  keyPattern: { a: 1, b: 1 }, indexBounds: { a: ["[MinKey, MaxKey]"], b: ["[MinKey, MaxKey]"] } } },
                executionStats: { executionTimeMillis: 100, totalKeysExamined: 300000, totalDocsExamined: 0, nReturned: 200000,
                  executionStages: { stage: "IXSCAN", nReturned: 200000, executionTimeMillisEstimate: 80, keysExamined: 300000 } } },
                nReturned: 200000, executionTimeMillisEstimate: 90 },
              { $unwind: { path: "$x" }, nReturned: 400000, executionTimeMillisEstimate: 150 }
            ] }
          }
        }
        """);

        var plan = ExplainPlanParser.TryParse(doc);

        Assert.That(plan, Is.Not.Null);
        Assert.That(plan!.Shards, Has.Count.EqualTo(1));
        Assert.That(plan.Findings.Any(x => x.Title == "Full index scan"), Is.True);
        Assert.That(plan.Findings.Any(x => x.Title.StartsWith("$unwind multiplies")), Is.True);
    }
}
