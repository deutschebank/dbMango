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
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using Rms.Risk.Mango.Interfaces;
using Rms.Risk.Mango.Language;
using Rms.Risk.Mango.Pivot.Core;
using Rms.Risk.Mango.Pivot.Core.Models;
using Rms.Risk.Mango.Pivot.Core.MongoDb;
using Rms.Risk.Mango.Pivot.UI.AggregationEditor;
using Rms.Risk.Mango.Services.Security;

namespace Rms.Risk.Mango.Services;

/// <summary>Builds authorized, captured host callbacks for the reusable aggregation editor.</summary>
public static class AggregationEditorHost
{
    /// <summary>Captures source context without changing the user session's current collection.</summary>
    public static AggregationEditorContext Create(IUserSession session, IAuthorizationService authorization, string collection,
        PivotDefinition? pivot = null, FilterExpressionTree.ExpressionGroup? extraFilter = null, int timeoutSeconds = 5)
    {
        var database = session.Database;
        var instance = session.DatabaseInstance;
        var parsed = pivot == null ? new MongoDbOnlyProxyDataSource.ParsedCollectionName { Name = collection } : MongoDbOnlyProxyDataSource.ParseCollectionName(collection);
        if (string.IsNullOrWhiteSpace(parsed.Name) || timeoutSeconds <= 0)
            return new()
            {
                Identity = database + "|" + instance + "|" + collection + "|" + timeoutSeconds,
                UnavailableReason = timeoutSeconds <= 0 ? "Set a positive numeric timeout to enable previews." : "Select a collection to enable previews."
            };
        if (parsed.IsClickHouse)
            return new() { Identity = database + "|" + instance + "|" + collection, UnavailableReason = "The visual aggregation editor supports MongoDB only. Keep using the text editor for this provider." };
        var definition = pivot?.Clone();
        var filter = (FilterExpressionTree.ExpressionGroup?)extraFilter?.Clone();
        var provider = session.PivotDataSource;
        var identityText = Newtonsoft.Json.JsonConvert.SerializeObject(new
        {
            database, instance, collection, timeoutSeconds,
            definition?.PivotType, definition?.KeyFields, definition?.DataFields, definition?.Filter, definition?.DrilldownFilter,
            ExtraFilter = filter, Provider = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(provider)
        });
        var identity = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identityText)));
        var time = TimeSpan.FromSeconds(Math.Clamp(timeoutSeconds, 1, 5));
        return new()
        {
            Identity = identity,
            Preview = Preview,
            DiscoverFields = Discover
        };

        async Task Authorize(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (!await session.CanAccess(authorization, DatabaseAccessPolicyExtensions.ReadAccessPolicy, database))
                throw new UnauthorizedAccessException("Read access is required for aggregation previews.");
        }

        async Task<AggregationPreviewResult> Preview(AggregationEditorState prefix, string stageId, int limit, CancellationToken token)
        {
            if (limit is < 1 or > 10) throw new ArgumentOutOfRangeException(nameof(limit));
            await Authorize(token);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(time);
            var effective = timeout.Token;
            if (!string.Equals(prefix.Collection, parsed.Name, StringComparison.Ordinal))
                throw new InvalidOperationException($"The template source '{prefix.Collection}' differs from the selected collection '{parsed.Name}'. Update the source explicitly.");
            var working = prefix.Clone();
            var extraction = new List<string>();
            if (!BoundBranch(working.Stages)) throw new ArgumentException("The selected preview stage no longer exists.", nameof(stageId));
            string json;
            if (definition != null)
            {
                var draft = definition.Clone();
                draft.CustomQuery = AggregationDocument.Export(working, draft.PivotType == PivotTypeEnum.AggregationForHumans ? AggregationSyntax.Afh : AggregationSyntax.Json);
                var unknown = AggregationDocument.Placeholders(draft.CustomQuery)
                    .Except(["KEYS", "KEYS_PRESERVE", "KEYS_FROM_ID_TO_ROOT", "EXTRA_FILTER"], StringComparer.Ordinal).ToArray();
                if (unknown.Length > 0) throw new InvalidOperationException("Unresolved placeholders: " + string.Join(", ", unknown));
                json = await provider.GetQueryTextAsync(collection, draft, filter, effective);
                if (string.IsNullOrWhiteSpace(json)) throw new InvalidOperationException("Pivot preprocessing did not produce a valid pipeline. Check placeholders, keys, filters and field mappings.");
            }
            else
            {
                var unresolved = AggregationDocument.Enabled(working.Stages).SelectMany(s => AggregationDocument.Placeholders(s.Text)).Distinct().ToArray();
                if (unresolved.Length > 0) throw new InvalidOperationException("No values are available for placeholders: " + string.Join(", ", unresolved));
                json = new BsonArray(working.Stages.Where(s => s.Enabled).Select(s => AggregationDocument.Json(s, working.Collection))).ToJson();
            }
            var pipeline = BsonSerializer.Deserialize<BsonArray>(json);
            var ast = LanguageParser.ParseAggregationJsonToAST(parsed.Name, pipeline.ToJson(new() { OutputMode = MongoDB.Bson.IO.JsonOutputMode.RelaxedExtendedJson }));
            ast.ValidateForExecution();
            pipeline.Add(new BsonDocument("$limit", limit + 1));
            var service = session.GetCustomMongoDbService(database, instance, parsed.Name);
            var documents = new List<BsonDocument>();
            var result = service.AggregatePreviewAsync(pipeline.ToJson(), new(limit + 1, time), effective);
            await foreach (var doc in result.WithCancellation(effective))
            {
                IEnumerable<BsonDocument> values = [doc];
                foreach (var path in extraction)
                    values = values.SelectMany(d => d.TryGetValue(path, out var value) && value is BsonArray array
                        ? array.OfType<BsonDocument>() : Enumerable.Empty<BsonDocument>());
                foreach (var value in values)
                {
                    documents.Add(value);
                    if (documents.Count > limit) break;
                }
                if (documents.Count > limit) break;
            }
            var visible = documents.Take(limit).ToArray();
            return new(AggregationPreviewNode.Build(visible), documents.Count > limit, AggregationFields.Observe(visible),
                extraction.Count > 0 ? "Contextual nested output from example parent documents; enclosing bindings are retained." : null);

            bool BoundBranch(List<AggregationEditorStage> stages)
            {
                foreach (var stage in stages)
                {
                    if (stage.Id == stageId) return true;
                    foreach (var branch in stage.Pipelines)
                    {
                        if (!AggregationDocument.All(branch.Value).Any(s => s.Id == stageId)) continue;
                        if (!stage.Enabled) throw new InvalidOperationException("The containing stage is disabled.");
                        var parent = AggregationDocument.Json(stage, parsed.Name);
                        var operation = parent.GetElement(0).Name;
                        var outputName = operation switch
                        {
                            "$facet" => branch.Key.Split('/').Last().Replace("~1", "/").Replace("~0", "~"),
                            "$lookup" => parent["$lookup"]["as"].AsString,
                            _ => throw new NotSupportedException("Contextual branch preview is unavailable for this stage. Expand its enclosing output instead.")
                        };
                        extraction.Add(outputName);
                        BoundBranch(branch.Value);
                        branch.Value.Add(AggregationDocument.Create(new BsonDocument("$limit", limit + 1).ToJson(), AggregationSyntax.Json));
                        return true;
                    }
                }
                return false;
            }
        }

        async Task<IReadOnlyList<AggregationField>> Discover(CancellationToken token)
        {
            await Authorize(token);
            if (parsed.Name.Length == 0) return [];
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(time);
            var fields = new Dictionary<string, AggregationField>(StringComparer.Ordinal);
            if (definition != null)
            {
                var metadata = await provider.GetAllMeta(token: timeout.Token);
                var entry = metadata.FirstOrDefault(c => !c.IsGroup && MongoDbOnlyProxyDataSource.ParseCollectionName(c.CollectionNameWithPrefix).Name == parsed.Name);
                if (entry != null)
                    foreach (var f in entry.FieldTypes.Take(2000)) fields[f.Key] = new(f.Key, f.Value.Type.Name, "metadata");
            }
            var service = session.GetCustomMongoDbService(database, instance, parsed.Name);
            var observed = 0;
            await foreach (var doc in service.AggregatePreviewAsync("[{\"$limit\":50}]", new(50, time), timeout.Token))
            {
                foreach (var field in AggregationFields.Observe([doc]))
                {
                    if (fields.Count >= 2000) break;
                    fields.TryAdd(field.Path, field);
                }
                if (++observed == 50 || fields.Count >= 2000) break;
            }
            return fields.Values.OrderBy(f => f.Path, StringComparer.Ordinal).Take(2000).ToArray();
        }
    }
}
