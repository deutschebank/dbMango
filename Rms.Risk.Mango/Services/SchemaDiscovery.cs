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
using Rms.Risk.Mango.Pivot.Core.MongoDb;

namespace Rms.Risk.Mango.Services;

/// <summary>A bounded streaming profile. Observations never modify an authored schema.</summary>
public sealed class SchemaDiscovery
{
    private int _nodes = 1;
    private readonly int _maxNodes;
    private readonly int _maxDepth;
    private readonly int _enumLimit;
    private readonly HashSet<string> _mapPaths;

    /// <summary>Creates a profile with explicit depth, distinct-path and retained-value limits.</summary>
    public SchemaDiscovery(int maxNodes = 10_000, int maxDepth = 40, int enumLimit = 20, IEnumerable<string>? mapPaths = null)
    {
        if (maxNodes < 1 || maxDepth < 1 || maxDepth > 100 || enumLimit < 0 || enumLimit > 100)
            throw new ArgumentOutOfRangeException(nameof(maxNodes), "Invalid profiling budgets.");
        _maxNodes = maxNodes;
        _maxDepth = maxDepth;
        _enumLimit = enumLimit;
        _mapPaths = new(mapPaths ?? [], StringComparer.Ordinal);
    }

    /// <summary>Root observation statistics.</summary>
    public SchemaObservation Root { get; } = new();
    /// <summary>Documents processed, not estimated collection size.</summary>
    public long Documents { get; private set; }
    /// <summary>Paths where observation was truncated by a resource budget.</summary>
    public HashSet<string> TruncatedPaths { get; } = new(StringComparer.Ordinal);
    /// <summary>Whether the input cursor exhausted normally.</summary>
    public bool Complete { get; private set; }
    /// <summary>Visible terminal status, including failures and partial reads.</summary>
    public string Status { get; private set; } = "Not started";

    /// <summary>Consumes a fresh cursor. Callers create a new profile for every discovery run.</summary>
    public async Task Run(IAsyncEnumerable<BsonDocument> documents, Func<Task>? progress, CancellationToken token,
        long maxDocuments = long.MaxValue, long maxBytes = long.MaxValue)
    {
        if (maxDocuments < 1 || maxBytes < 1) throw new ArgumentOutOfRangeException(nameof(maxDocuments));
        if (Documents != 0 || Status != "Not started") throw new InvalidOperationException("Start a fresh profile for each scan.");
        Status = "Running";
        long bytes = 0;
        try
        {
            await foreach (var document in documents.WithCancellation(token))
            {
                token.ThrowIfCancellationRequested();
                var size = document.ToBson().LongLength;
                if (Documents >= maxDocuments || size > maxBytes - bytes)
                {
                    Status = "Document/byte budget reached; partial observations";
                    return;
                }
                bytes += size;
                Observe(document, Root, "", "", 0);
                Documents++;
                if (Documents % 100 == 0 && progress != null) await progress();
            }
            Complete = true;
            Status = TruncatedPaths.Count == 0 ? "Cursor complete" : "Cursor complete; observation coverage truncated";
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            Status = "Cancelled or timed out; partial observations";
            throw;
        }
        catch (Exception)
        {
            Status = "Failed; partial observations";
            throw;
        }
        finally { if (progress != null) await progress(); }
    }

    /// <summary>Builds a permissive structure/type proposal, never inferred ranges, enums or requiredness.</summary>
    public BsonDocument Propose() => Build(Root);

    /// <summary>Constructs read-only pipelines; sampling does not imply a cheap or uniform read.</summary>
    public static string Pipeline(BsonDocument filter, int? sampleSize)
    {
        if (sampleSize is <= 0) throw new ArgumentOutOfRangeException(nameof(sampleSize));
        var pipeline = new BsonArray();
        if (filter.ElementCount > 0) pipeline.Add(new BsonDocument("$match", filter));
        if (sampleSize.HasValue) pipeline.Add(new BsonDocument("$sample", new BsonDocument("size", sampleSize.Value)));
        return pipeline.ToJson();
    }

    private void Observe(BsonValue value, SchemaObservation node, string path, string schemaPath, int depth)
    {
        node.Present++;
        var type = TypeAlias(value);
        node.Types[type] = node.Types.GetValueOrDefault(type) + 1;
        if (_enumLimit > 0 && !node.EnumOverflow && value is not BsonDocument and not BsonArray)
        {
            if (!node.Values.Contains(value))
            {
                // Large scalar values must not turn a bounded distinct-value budget into unbounded retention.
                if (value.ToJson().Length > 256 || node.Values.Count == _enumLimit)
                {
                    node.EnumOverflow = true;
                    node.Values.Clear();
                }
                else node.Values.Add(value.DeepClone());
            }
        }
        if (value is not BsonDocument && value is not BsonArray) return;
        if (depth >= _maxDepth)
        {
            Truncate(path);
            return;
        }
        if (value is BsonDocument document)
        {
            node.Objects++;
            foreach (var element in document)
            {
                if (_mapPaths.Contains(schemaPath))
                {
                    if (node.AdditionalProperties == null)
                    {
                        if (_nodes >= _maxNodes) { Truncate(path + "/*"); break; }
                        node.AdditionalProperties = new();
                        _nodes++;
                    }
                    Observe(element.Value, node.AdditionalProperties, path + "/*", schemaPath + "/additionalProperties", depth + 1);
                    continue;
                }
                var childPath = $"{path}/{Rms.Risk.Mango.Pivot.UI.SchemaEditor.SchemaEditorSession.Escape(element.Name)}";
                if (!node.Properties.TryGetValue(element.Name, out var child))
                {
                    if (_nodes >= _maxNodes) { Truncate(childPath); continue; }
                    node.Properties[element.Name] = child = new();
                    _nodes++;
                }
                Observe(element.Value, child, childPath, schemaPath + "/properties/" + Rms.Risk.Mango.Pivot.UI.SchemaEditor.SchemaEditorSession.Escape(element.Name), depth + 1);
            }
        }
        else if (value is BsonArray array)
        {
            node.Arrays++;
            if (array.Count == 0) node.EmptyArrays++;
            foreach (var item in array)
            {
                if (node.Items == null)
                {
                    if (_nodes >= _maxNodes) { Truncate(path + "/[]"); break; }
                    node.Items = new();
                    _nodes++;
                }
                Observe(item, node.Items, path + "/[]", schemaPath + "/items", depth + 1);
            }
        }
    }

    private void Truncate(string path)
    {
        if (TruncatedPaths.Count < 100) TruncatedPaths.Add(path.Length > 0 ? path : "$");
    }

    private static BsonDocument Build(SchemaObservation observation)
    {
        var schema = new BsonDocument();
        var types = observation.Types.Keys.Order(StringComparer.Ordinal).ToArray();
        if (types.Length == 1) schema["bsonType"] = types[0];
        else if (types.Length > 1) schema["bsonType"] = new BsonArray(types);
        if (observation.Properties.Count > 0)
            schema["properties"] = new BsonDocument(observation.Properties.OrderBy(x => x.Key, StringComparer.Ordinal)
                .Select(x => new BsonElement(x.Key, Build(x.Value))));
        if (observation.Items != null) schema["items"] = Build(observation.Items);
        if (observation.AdditionalProperties != null) schema["additionalProperties"] = Build(observation.AdditionalProperties);
        return schema;
    }

    private static string TypeAlias(BsonValue value) => value.BsonType switch
    {
        BsonType.Document => "object", BsonType.Array => "array", BsonType.String => "string",
        BsonType.Boolean => "bool", BsonType.Int32 => "int", BsonType.Int64 => "long",
        BsonType.Double => "double", BsonType.Decimal128 => "decimal", BsonType.DateTime => "date",
        BsonType.ObjectId => "objectId", BsonType.Binary => "binData", BsonType.Null => "null",
        BsonType.Timestamp => "timestamp", BsonType.RegularExpression => "regex",
        BsonType.JavaScript => "javascript", BsonType.JavaScriptWithScope => "javascriptWithScope",
        BsonType.Symbol => "symbol", BsonType.Undefined => "undefined", BsonType.MinKey => "minKey",
        BsonType.MaxKey => "maxKey", _ => throw new NotSupportedException($"Unsupported BSON type {value.BsonType}.")
    };
}

/// <summary>Counts are relative to parent objects or array items, not always collection documents.</summary>
public sealed class SchemaObservation
{
    /// <summary>Value instances encountered.</summary>
    public long Present { get; internal set; }
    /// <summary>Instances whose value was an object.</summary>
    public long Objects { get; internal set; }
    /// <summary>Instances whose value was an array.</summary>
    public long Arrays { get; internal set; }
    /// <summary>Arrays with no elements and therefore no item-type evidence.</summary>
    public long EmptyArrays { get; internal set; }
    /// <summary>Counts by exact BSON type.</summary>
    public Dictionary<string, long> Types { get; } = new(StringComparer.Ordinal);
    /// <summary>Named child observations.</summary>
    public Dictionary<string, SchemaObservation> Properties { get; } = new(StringComparer.Ordinal);
    /// <summary>All observed item instances, including mixed item types.</summary>
    public SchemaObservation? Items { get; internal set; }
    /// <summary>Values pooled across arbitrary object keys when this level is a map.</summary>
    public SchemaObservation? AdditionalProperties { get; internal set; }
    /// <summary>Optional bounded enum candidates, never enforced automatically.</summary>
    public List<BsonValue> Values { get; } = [];
    /// <summary>Whether retained candidate values were dropped at the configured budget.</summary>
    public bool EnumOverflow { get; internal set; }
}
