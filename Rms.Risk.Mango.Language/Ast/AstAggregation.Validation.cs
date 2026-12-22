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

public partial class AstAggregation
{
    /// <summary>Validates stage placement and execution restrictions, optionally permitting writes and change streams.</summary>
    public void ValidateForExecution(bool allowWrites = false, bool allowChangeStreams = false)
    {
        ValidatePipeline(AsJson()!.AsArray(), null);

        void ValidatePipeline(JsonArray stages, string? parent)
        {
            for (var index = 0; index < stages.Count; index++)
            {
                if (stages[index] is not JsonObject { Count: 1 } stage)
                    throw new ArgumentException("Each pipeline stage must contain exactly one operator.");
                var name = stage.First().Key;
                var body = stage.First().Value;
                if (name is "$currentOp" or "$listSessions" or "$listLocalSessions" or "$listClusterCatalog"
                    or "$listSampledQueries" or "$querySettings" or "$queryStats" or "$shardedDataDistribution")
                {
                    if (parent != null || SourceKind != AggregationSourceKind.Database)
                        throw new ArgumentException($"{name} requires a top-level database source.");
                    if (name != "$listLocalSessions" && SourceName != "admin")
                        throw new ArgumentException($"{name} requires the admin database.");
                }
                if (parent == null && SourceKind != AggregationSourceKind.Collection &&
                    name is "$geoNear" or "$collStats" or "$indexStats" or "$planCacheStats" or "$listSearchIndexes")
                    throw new ArgumentException($"{name} requires a collection source.");
                if ((name is "$geoNear" or "$documents" or "$search" or "$searchMeta" or "$vectorSearch" or "$changeStream" ||
                    AstStageRawBody.Keywords.TryGetValue(name, out var keyword) && keyword.StartsWith("INSPECT ", StringComparison.Ordinal)) && index != 0)
                    throw new ArgumentException($"{name} must be the first stage in its pipeline.");
                if (name is "$out" or "$merge")
                {
                    if (!allowWrites) throw new InvalidOperationException("Write stages require explicit write execution; they are disabled in previews.");
                    if (index != stages.Count - 1 || parent != null)
                        throw new ArgumentException($"{name} must be terminal and cannot be nested.");
                }
                if (name == "$changeStream")
                {
                    if (!allowChangeStreams) throw new InvalidOperationException("Change streams require a dedicated streaming executor.");
                    if (parent != null) throw new ArgumentException("$changeStream cannot be nested.");
                    if (body is JsonObject options && new[] { "resumeAfter", "startAfter", "startAtOperationTime" }.Count(options.ContainsKey) > 1)
                        throw new ArgumentException("Change stream resume/start options are mutually exclusive.");
                }
                if (name == "$changeStreamSplitLargeEvent" &&
                    (parent != null || index != stages.Count - 1 || stages[0]?["$changeStream"] == null))
                    throw new ArgumentException("$changeStreamSplitLargeEvent must be last in a change stream pipeline.");
                if (name == "$documents" && parent == null && SourceKind == AggregationSourceKind.Collection)
                    throw new ArgumentException("$documents requires a collectionless source.");
                if (parent == "$merge" && name is not ("$addFields" or "$set" or "$project" or "$unset" or "$replaceRoot" or "$replaceWith"))
                    throw new ArgumentException($"{name} is not allowed in a merge update pipeline.");
                if (parent == "$facet" && name is "$facet" or "$geoNear" or "$documents" or "$search" or "$searchMeta" or "$vectorSearch" or "$collStats" or "$indexStats" or "$planCacheStats")
                    throw new ArgumentException($"{name} is not allowed in a facet pipeline.");
                if (body is not JsonObject obj) continue;
                if (name is "$lookup" or "$unionWith" && obj["pipeline"] is JsonArray pipeline)
                    ValidatePipeline(pipeline, name);
                if (name == "$merge" && obj["whenMatched"] is JsonArray update)
                    ValidatePipeline(update, "$merge");
                if (name == "$facet")
                    foreach (var nested in obj)
                        ValidatePipeline(nested.Value!.AsArray(), "$facet");
                if (name is "$rankFusion" or "$scoreFusion" && obj["input"]?["pipelines"] is JsonObject inputs)
                    foreach (var input in inputs)
                        ValidatePipeline(input.Value!.AsArray(), name);
            }
        }
    }
}
