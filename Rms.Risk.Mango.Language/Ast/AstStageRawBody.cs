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
namespace Rms.Risk.Mango.Language.Ast;

public sealed class AstStageRawBody : AstStage
{
    protected override bool RejectOptionCollisions => true;
    public static IReadOnlyDictionary<string, string> Keywords { get; } = new Dictionary<string, string>
    {
        ["$search"] = "SEARCH",
        ["$searchMeta"] = "SEARCH META",
        ["$vectorSearch"] = "VECTOR SEARCH",
        ["$rankFusion"] = "RANK FUSION",
        ["$score"] = "SCORE",
        ["$scoreFusion"] = "SCORE FUSION",
        ["$changeStream"] = "CHANGE STREAM",
        ["$changeStreamSplitLargeEvent"] = "SPLIT LARGE EVENTS",
        ["$collStats"] = "INSPECT COLLECTION",
        ["$indexStats"] = "INSPECT INDEXES",
        ["$planCacheStats"] = "INSPECT PLAN CACHE",
        ["$currentOp"] = "INSPECT OPERATIONS",
        ["$listSessions"] = "INSPECT SESSIONS",
        ["$listLocalSessions"] = "INSPECT LOCAL SESSIONS",
        ["$listSearchIndexes"] = "INSPECT SEARCH INDEXES",
        ["$listClusterCatalog"] = "INSPECT CLUSTER CATALOG",
        ["$listSampledQueries"] = "INSPECT SAMPLED QUERIES",
        ["$querySettings"] = "INSPECT QUERY SETTINGS",
        ["$queryStats"] = "INSPECT QUERY STATS",
        ["$shardedDataDistribution"] = "INSPECT SHARDED DISTRIBUTION"
    };

    private readonly JsonObject _body;

    public AstStageRawBody(string stageName, JsonObject body)
    {
        if (!Keywords.ContainsKey(stageName))
            throw new ArgumentException($"Unknown raw-body stage {stageName}.", nameof(stageName));
        if (stageName is "$indexStats" or "$changeStreamSplitLargeEvent" or "$shardedDataDistribution" && body.Count != 0)
            throw new ArgumentException($"{stageName} requires an empty object.", nameof(body));
        StageName = stageName;
        _body = (JsonObject)body.DeepClone();
    }

    public string StageName { get; }
    public string Keyword => Keywords[StageName];
    public JsonObject Body => (JsonObject)_body.DeepClone();

    public override void Append(StringBuilder sb, int indent)
    {
        sb.Append($"{Spaces(indent)}{Keyword}");
        if (StageName != "$changeStreamSplitLargeEvent")
            sb.Append($" {_body.ToJsonString()}");
        AppendOptions(sb);
        sb.AppendLine();
    }

    public override JsonNode? AsJson()
    {
        if (StageName is "$indexStats" or "$changeStreamSplitLargeEvent" or "$shardedDataDistribution" &&
            Options is { Count: > 0 })
            throw new ArgumentException($"{StageName} requires an empty object, including OPTIONS.");
        return ApplyOptions(new JsonObject { [StageName] = _body.DeepClone() });
    }
}
