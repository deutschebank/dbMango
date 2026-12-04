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
using System.Text;
using MongoDB.Bson;
using Rms.Risk.Mango.Pivot.Core.Models;

namespace Rms.Risk.Mango.Pivot.UI.AggregationEditor;

/// <summary>Captured host callbacks; no application-specific services are required by the editor.</summary>
public sealed class AggregationEditorContext
{
    /// <summary>Changes whenever authorized source, filters, keys or provider change.</summary>
    public string Identity { get; init; } = Guid.NewGuid().ToString("N");
    /// <summary>Reason preview execution is unavailable.</summary>
    public string? UnavailableReason { get; init; }
    /// <summary>Resolves and executes a captured prefix with server bounds.</summary>
    public Func<AggregationEditorState, string, int, CancellationToken, Task<AggregationPreviewResult>>? Preview { get; init; }
    /// <summary>Discovers source fields using bounded reads.</summary>
    public Func<CancellationToken, Task<IReadOnlyList<AggregationField>>>? DiscoverFields { get; init; }
}

/// <summary>A declared or observed field suggestion.</summary>
public sealed record AggregationField(string Path, string Type, string Origin);

/// <summary>Bounded display data returned by a preview.</summary>
public sealed record AggregationPreviewResult(IReadOnlyList<AggregationPreviewNode> Documents, bool HasMore, IReadOnlyList<AggregationField> Fields, string? ContextNote = null);

/// <summary>A bounded, BSON-aware preview tree; never retains the original BSON document.</summary>
public sealed record AggregationPreviewNode(string Name, string Value, IReadOnlyList<AggregationPreviewNode> Children, bool Truncated = false)
{
    /// <summary>Creates display data with a 128 KiB UTF-8 content budget and 1,000 node limit.</summary>
    public static IReadOnlyList<AggregationPreviewNode> Build(IReadOnlyList<BsonDocument> documents)
    {
        var bytes = 0;
        var nodes = 0;
        return documents.Select((d, i) =>
        {
            bytes = 120 * 1024 / Math.Max(1, documents.Count);
            nodes = 1000 / Math.Max(1, documents.Count);
            return Read(d, $"Document {i + 1}", 0);
        }).ToArray();

        AggregationPreviewNode Read(BsonValue value, string name, int depth)
        {
            name = Short(name, 256);
            if (--nodes < 0 || bytes < 4096) return new(name, "Display budget reached", [], true);
            bytes -= name.Length * 6 + 256;
            if (depth >= 12) return new(name, "Maximum display depth reached", [], true);
            if (value is BsonDocument obj)
                return Container(obj.Select(e => (e.Name, e.Value)), $"object ({obj.ElementCount} fields)", obj.ElementCount);
            if (value is BsonArray array)
                return Container(array.Select((v, i) => (i.ToString(), v)), $"array ({array.Count} items)", array.Count);
            if (value is BsonString longString && longString.Value.Length > 256)
            {
                var chunks = new List<AggregationPreviewNode>();
                var offset = 0;
                while (offset < Math.Min(longString.Value.Length, 8192) && bytes > 4096 && nodes > 0)
                {
                    var end = Math.Min(offset + 256, longString.Value.Length);
                    chunks.Add(Read(new BsonString(longString.Value[offset..end]), $"Characters {offset + 1}-{end}", depth + 1));
                    offset = end;
                }
                return new(name, $"\"{Short(longString.Value, 256)}\" [String, {longString.Value.Length} characters]", chunks, offset < longString.Value.Length);
            }
            var text = value.BsonType switch
            {
                BsonType.String => "\"" + Short(value.AsString, 256) + "\"",
                BsonType.Binary => $"binary ({value.AsBsonBinaryData.Bytes.Length} bytes)",
                _ => Short(value.ToString() ?? "null", 256)
            };
            bytes -= text.Length * 6;
            return new(name, $"{text} [{value.BsonType}]", [], value.IsString && value.AsString.Length > 256);

            AggregationPreviewNode Container(IEnumerable<(string Name, BsonValue Value)> entries, string label, int count)
            {
                var children = new List<AggregationPreviewNode>();
                foreach (var item in entries.Take(200))
                {
                    if (nodes <= 0 || bytes < 4096) break;
                    children.Add(Read(item.Value, item.Name, depth + 1));
                }
                return new(name, label, children, children.Count < count);
            }
        }
    }
    private static string Short(string value, int limit) => value.Length > limit ? value[..limit] + "..." : value;
}

/// <summary>Conservative bounded discovery of field paths in observed documents.</summary>
public static class AggregationFields
{
    /// <summary>Derives conservative stage-input suggestions, including unpreviewed shape changes.</summary>
    public static IReadOnlyList<AggregationField> Input(AggregationEditorState state, string id, IReadOnlyList<AggregationField> source)
    {
        IReadOnlyList<AggregationField>? found = null;
        Walk(state.Stages, source);
        return found ?? [];
        void Walk(List<AggregationEditorStage> stages, IReadOnlyList<AggregationField> initial)
        {
            var fields = initial;
            foreach (var stage in stages)
            {
                if (stage.Id == id) { found = fields; return; }
                if (!stage.Enabled) continue;
                foreach (var branch in stage.Pipelines)
                    Walk(branch.Value, branch.Key.StartsWith("/$facet/", StringComparison.Ordinal) ? fields : []);
                if (found != null) return;
                if (AggregationDocument.Placeholders(stage.Text).Count > 0) { fields = []; continue; }
                var json = AggregationDocument.Json(stage, state.Collection);
                var e = json.GetElement(0);
                if (e.Name == "$group")
                {
                    fields = Shape(e.Value.AsBsonDocument).ToArray();
                }
                else if (e.Name is "$replaceWith" or "$replaceRoot")
                {
                    var value = e.Name == "$replaceRoot" ? e.Value["newRoot"] : e.Value;
                    fields = value is BsonDocument replacement ? Shape(replacement).ToArray() : [];
                }
                else if (e.Name is "$set" or "$addFields")
                {
                    var names = e.Value.AsBsonDocument.Names.ToHashSet(StringComparer.Ordinal);
                    fields = fields.Where(f => !names.Contains(f.Path)).Concat(names.Select(n => new AggregationField(n, "unknown", "inferred"))).ToArray();
                }
                else if (e.Name == "$project")
                {
                    var project = e.Value.AsBsonDocument;
                    var exclusion = project.Where(p => p.Name != "_id").All(p => p.Value is BsonInt32 n && n.Value == 0);
                    fields = exclusion ? fields.Where(f => !project.Contains(f.Path) || project[f.Path] != 0).ToArray()
                        : project.Where(p => p.Value != 0).Select(p => new AggregationField(p.Name, fields.FirstOrDefault(f => f.Path == p.Name)?.Type ?? "unknown", "inferred")).ToArray();
                }
                else if (e.Name == "$unset")
                {
                    var names = e.Value is BsonArray a ? a.Select(v => v.AsString).ToArray() : [e.Value.AsString];
                    fields = fields.Where(f => !names.Any(n => f.Path == n || f.Path.StartsWith(n + ".", StringComparison.Ordinal))).ToArray();
                }
                else if (e.Name == "$lookup")
                    fields = fields.Concat([new AggregationField(e.Value["as"].AsString, "Array", "inferred")]).ToArray();
                else if (e.Name == "$count")
                    fields = [new(e.Value.AsString, "Int64", "inferred")];
                else if (e.Name == "$facet")
                    fields = e.Value.AsBsonDocument.Names.Select(n => new AggregationField(n, "Array", "inferred")).ToArray();
                else if (e.Name is not ("$match" or "$sort" or "$limit" or "$skip" or "$sample" or "$unwind"))
                    fields = [];
            }
        }
        static IEnumerable<AggregationField> Shape(BsonDocument doc)
        {
            foreach (var e in doc)
            {
                yield return new(e.Name, e.Value is BsonDocument ? "Object / expression" : "unknown", "inferred");
                if (e.Name == "_id" && e.Value is BsonDocument keys && keys.Names.All(n => !n.StartsWith('$')))
                    foreach (var key in keys.Names) yield return new("_id." + key, "unknown", "inferred");
            }
        }
    }

    /// <summary>Infers paths without treating sample absence as a missing-field error.</summary>
    public static IReadOnlyList<AggregationField> Observe(IEnumerable<BsonDocument> documents)
    {
        var fields = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var budget = 2000;
        foreach (var doc in documents.Take(50)) Visit(doc, "", 0);
        var result = new List<AggregationField>();
        var payloadBudget = 6 * 1024;
        foreach (var field in fields.Select(p => new AggregationField(p.Key, string.Join(" | ", p.Value.Order()), "observed")))
        {
            var cost = (field.Path.Length + field.Type.Length + field.Origin.Length) * 6 + 128;
            if (cost > payloadBudget) continue;
            payloadBudget -= cost;
            result.Add(field);
        }
        return result;
        void Visit(BsonValue value, string path, int depth)
        {
            if (--budget < 0 || depth > 8 || path.Length > 512) return;
            if (path.Length > 0)
            {
                if (!fields.TryGetValue(path, out var types)) fields[path] = types = [];
                types.Add(value.BsonType.ToString());
            }
            if (value is BsonDocument obj)
                foreach (var e in obj.Take(200)) Visit(e.Value, path.Length == 0 ? e.Name : path + "." + e.Name, depth + 1);
            else if (value is BsonArray array)
                foreach (var item in array.Take(20)) Visit(item, path + "[]", depth + 1);
        }
    }
}
