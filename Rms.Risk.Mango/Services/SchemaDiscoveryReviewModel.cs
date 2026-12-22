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
using Rms.Risk.Mango.Pivot.UI.SchemaEditor;

namespace Rms.Risk.Mango.Services;

/// <summary>Cached discovery navigation and atomic bulk edits, separate from the authored schema.</summary>
public sealed class SchemaDiscoveryReviewModel
{
    private readonly SchemaObservation _source;
    private readonly Dictionary<string, SchemaDiscoveryField> _fields = new(StringComparer.Ordinal);
    private readonly HashSet<string> _complete = new(StringComparer.Ordinal);

    /// <summary>Projects observed keys as named fields or shared map values without changing source evidence.</summary>
    public SchemaDiscoveryReviewModel(SchemaObservation source, IEnumerable<string>? maps = null)
    {
        _source = source;
        Maps = new(maps ?? [], StringComparer.Ordinal);
        Root = Walk(source, "", "", "$ document", null, "", source.Present);
        Fields = _fields.Values.ToArray();
        UpdateCompletion();
    }

    /// <summary>Explicit arbitrary-key levels, addressed by schema pointer.</summary>
    public HashSet<string> Maps { get; }
    /// <summary>Root document evidence.</summary>
    public SchemaDiscoveryField Root { get; }
    /// <summary>Precomputed fields for search; rendering never walks the observation tree.</summary>
    public IReadOnlyList<SchemaDiscoveryField> Fields { get; }
    /// <summary>Explicitly reviewed values; parent clusters complete only when their descendants do.</summary>
    public HashSet<string> Reviewed { get; } = new(StringComparer.Ordinal);
    /// <summary>Whether this field and its complete nested shape have been reviewed.</summary>
    public bool IsComplete(SchemaDiscoveryField field) => _complete.Contains(field.SchemaPath);
    /// <summary>Restores review progress, including when undoing a bulk transaction.</summary>
    public void SetReviewed(IEnumerable<string> pointers)
    {
        var saved = pointers.ToArray();
        Reviewed.Clear();
        Reviewed.UnionWith(saved.Where(_fields.ContainsKey));
        UpdateCompletion();
    }

    /// <summary>Marks explicit values, or an explicitly accepted complete subtree, as reviewed.</summary>
    public void MarkReviewed(IEnumerable<string> pointers, bool subtree = false)
    {
        foreach (var field in subtree ? SubtreeFields(pointers) : pointers.Select(Field))
            Reviewed.Add(field.SchemaPath);
        UpdateCompletion();
    }

    /// <summary>Finds selected subtrees in bounded path-depth time, including overlapping selections only once.</summary>
    public IEnumerable<SchemaDiscoveryField> SubtreeFields(IEnumerable<string> pointers)
    {
        var selected = pointers.ToHashSet(StringComparer.Ordinal);
        foreach (var field in Fields)
        {
            var ancestor = field;
            while (true)
            {
                if (selected.Contains(ancestor.SchemaPath)) { yield return field; break; }
                if (ancestor.SchemaPath.Length == 0) break;
                ancestor = Field(ancestor.ParentSchemaPath);
            }
        }
    }
    /// <summary>Finds one unambiguously addressed evidence node.</summary>
    public SchemaDiscoveryField Field(string pointer) => _fields.TryGetValue(pointer, out var field)
        ? field : throw new InvalidOperationException("The selected evidence changed. Select the fields again.");

    /// <summary>Creates a shared-value projection at independently selected object levels.</summary>
    public SchemaDiscoveryReviewModel WithMaps(IReadOnlyCollection<string> pointers)
    {
        var selected = pointers.ToHashSet(StringComparer.Ordinal);
        foreach (var pointer in pointers)
        {
            if (Field(pointer).Observation.Objects == 0)
                throw new InvalidOperationException("Any-key maps can only be created from objects.");
            var observed = Field(pointer).Observation;
            if (observed.Properties.Count == 0 && observed.AdditionalProperties is not { Present: > 0 })
                throw new InvalidOperationException("No values were observed inside this object. Scan more documents or author its value shape in the schema editor.");
            var ancestor = Field(pointer);
            while (ancestor.SchemaPath.Length > 0)
            {
                ancestor = Field(ancestor.ParentSchemaPath);
                if (selected.Contains(ancestor.SchemaPath))
                    throw new InvalidOperationException("Convert the outer object first, then choose a level inside its shared value shape.");
            }
        }
        var result = new SchemaDiscoveryReviewModel(_source, Maps.Concat(pointers));
        var replaced = SubtreeFields(pointers).Select(x => x.SchemaPath).ToHashSet(StringComparer.Ordinal);
        result.SetReviewed(Reviewed.Except(replaced));
        result.MarkReviewed(pointers.Concat(pointers.Select(x => x + "/additionalProperties")));
        return result;
    }

    /// <summary>Builds a permissive proposal including explicit arbitrary-key levels and fixed descendants.</summary>
    public BsonDocument Proposal(string pointer = "")
    {
        var field = Field(pointer);
        var result = new BsonDocument();
        var types = field.Observation.Types.Keys.Order(StringComparer.Ordinal).ToArray();
        if (types.Length > 0) result["bsonType"] = types.Length == 1 ? new BsonString(types[0]) : new BsonArray(types);
        foreach (var child in field.Children)
        {
            if (child.Property != null)
            {
                if (!result.Contains("properties")) result["properties"] = new BsonDocument();
                result["properties"][child.Property] = Proposal(child.SchemaPath);
            }
            else result[child.SchemaPath.EndsWith("/items", StringComparison.Ordinal) ? "items" : "additionalProperties"] = Proposal(child.SchemaPath);
        }
        if (field.IsMap && !result.Contains("additionalProperties")) result["additionalProperties"] = new BsonDocument();
        return result;
    }

    /// <summary>Applies selected shapes in one detached transaction, retaining existing authored constraints.</summary>
    public BsonDocument UseShapes(BsonDocument schema, IEnumerable<string> pointers, bool replaceTypes = true)
    {
        var result = schema.DeepClone().AsBsonDocument;
        foreach (var pointer in pointers)
        {
            var target = EnsurePath(result, pointer);
            var proposal = Proposal(pointer);
            if (Field(pointer).Observation.Types.Count == 0)
                throw new InvalidOperationException("No value type was observed here. Scan more documents or define the value shape in the schema editor.");
            if (replaceTypes && proposal.TryGetValue("bsonType", out var types)) target["bsonType"] = types;
            FillMissing(target, proposal);
            EnsureAncestorTypes(result, pointer);
        }
        return result;
    }

    /// <summary>Returns only identical authored (or not-yet-authored inferred) rules for a selection.</summary>
    public BsonDocument CommonSchema(BsonDocument schema, IEnumerable<string> pointers)
    {
        BsonDocument? common = null;
        foreach (var pointer in pointers)
        {
            var node = ExistingNode(schema, pointer) ?? Proposal(pointer);
            if (common == null) common = node.DeepClone().AsBsonDocument;
            else
                foreach (var name in common.Names.ToArray())
                    if (!node.TryGetValue(name, out var value) || !common[name].Equals(value)) common.Remove(name);
            if (common.ElementCount == 0) break;
        }
        return common ?? new BsonDocument();
    }

    /// <summary>Applies just the changed rules to independent selected nodes, preserving their other differences.</summary>
    public BsonDocument EditDetails(BsonDocument schema, IEnumerable<string> pointers, BsonDocument before, BsonDocument after)
    {
        var selected = pointers.ToHashSet(StringComparer.Ordinal);
        foreach (var pointer in selected)
        {
            var ancestor = Field(pointer);
            while (ancestor.SchemaPath.Length > 0)
            {
                ancestor = Field(ancestor.ParentSchemaPath);
                if (selected.Contains(ancestor.SchemaPath))
                    throw new InvalidOperationException("For shared details, select nodes without also selecting their ancestors. Bulk review actions can still process the whole selection.");
            }
        }
        var result = schema.DeepClone().AsBsonDocument;
        foreach (var pointer in selected)
        {
            var existing = ExistingNode(result, pointer);
            var target = EnsurePath(result, pointer);
            if (existing == null) FillMissing(target, Proposal(pointer));
            if (pointer.Length > 0) EnsureAncestorTypes(result, Field(pointer).ParentSchemaPath);
            Patch(target, before, after);
        }
        return result;
    }

    /// <summary>Whether an evidence path has an explicit node in the authored schema, independent of review progress.</summary>
    public static bool ContainsNode(BsonDocument schema, string pointer) =>
        ExistingNode(schema, pointer, false) is { } node && (pointer.Length > 0 || node.ElementCount > 0);

    private static BsonDocument? ExistingNode(BsonDocument schema, string pointer, bool throwOnConflict = true)
    {
        var current = schema;
        if (pointer.Length == 0) return current;
        foreach (var part in pointer[1..].Split('/').Select(x => x.Replace("~1", "/").Replace("~0", "~")))
        {
            if (!current.TryGetValue(part, out var value)) return null;
            if (value is not BsonDocument child)
            {
                if (throwOnConflict) throw new FormatException("This evidence path conflicts with an authored tuple or constraint. Edit that branch in JSON first.");
                return null;
            }
            current = child;
        }
        return current;
    }

    private static void Patch(BsonDocument target, BsonDocument before, BsonDocument after)
    {
        foreach (var name in before.Names.Where(x => !after.Contains(x)).ToArray()) target.Remove(name);
        foreach (var entry in after)
        {
            var hadValue = before.TryGetValue(entry.Name, out var previous);
            if (hadValue && previous.Equals(entry.Value)) continue;
            if (entry.Value is BsonDocument next && (!hadValue || previous is BsonDocument))
            {
                if (!target.TryGetValue(entry.Name, out var existing) || existing is not BsonDocument)
                    target[entry.Name] = existing = new BsonDocument();
                Patch(existing.AsBsonDocument, previous as BsonDocument ?? new BsonDocument(), next);
            }
            else target[entry.Name] = entry.Value.DeepClone();
        }
    }

    /// <summary>Changes requiredness for all selected named fields, never for wildcard keys or array items.</summary>
    public BsonDocument SetRequired(BsonDocument schema, IEnumerable<string> pointers, bool required)
    {
        var result = schema.DeepClone().AsBsonDocument;
        var fields = pointers.Select(Field).ToArray();
        if (fields.Any(x => x.Property == null))
            throw new InvalidOperationException("Select named fields, not array items or arbitrary keys, to change requiredness.");
        foreach (var group in fields.GroupBy(x => x.ParentSchemaPath, StringComparer.Ordinal))
        {
            var parent = EnsurePath(result, group.Key);
            if (parent.TryGetValue("required", out var existing) && existing is not BsonArray)
                throw new FormatException("Repair the parent's required list first.");
            var list = parent.GetValue("required", new BsonArray()).AsBsonArray;
            if (!list.All(x => x.IsString)) throw new FormatException("Required lists must contain field names.");
            var names = group.Select(x => x.Property!).ToHashSet(StringComparer.Ordinal);
            var existingNames = list.Select(x => x.AsString);
            var updated = new BsonArray(required ? existingNames.Concat(names).Distinct(StringComparer.Ordinal) : existingNames.Where(x => !names.Contains(x)));
            if (updated.Count == 0) parent.Remove("required");
            else parent["required"] = updated;
        }
        foreach (var field in fields) EnsureAncestorTypes(result, field.SchemaPath);
        return result;
    }

    /// <summary>Replaces explicit key rules only at selected levels; descendants keep their inferred named shape.</summary>
    public BsonDocument ApplyMaps(BsonDocument schema, IEnumerable<string> pointers)
    {
        var result = schema.DeepClone().AsBsonDocument;
        foreach (var pointer in pointers)
        {
            var target = EnsurePath(result, pointer);
            var advanced = new[] { "patternProperties", "dependencies", "allOf", "anyOf", "oneOf", "not" }.Where(target.Contains).ToArray();
            if (advanced.Length > 0)
                throw new InvalidOperationException($"Edit advanced rules ({string.Join(", ", advanced)}) at {Field(pointer).DisplayPath} before converting it to an any-key map.");
            var proposal = Proposal(pointer);
            target.Remove("properties");
            target.Remove("required");
            target["bsonType"] = proposal["bsonType"];
            target["additionalProperties"] = proposal["additionalProperties"];
            EnsureAncestorTypes(result, pointer);
        }
        return result;
    }

    /// <summary>Reads native shared-value shapes so subsequent scans pool keys before path budgets are consumed.</summary>
    public static HashSet<string> FindMaps(BsonDocument schema)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        Walk(schema, "");
        return result;
        void Walk(BsonDocument node, string path)
        {
            if (node.TryGetValue("additionalProperties", out var additional) && additional is BsonDocument shared
                && (!node.TryGetValue("properties", out var named) || named is BsonDocument { ElementCount: 0 })
                && !node.Contains("patternProperties"))
            {
                result.Add(path);
                Walk(shared, path + "/additionalProperties");
            }
            if (node.TryGetValue("properties", out var properties) && properties is BsonDocument fields)
                foreach (var entry in fields)
                    if (entry.Value is BsonDocument child) Walk(child, path + "/properties/" + SchemaEditorSession.Escape(entry.Name));
            if (node.TryGetValue("items", out var items) && items is BsonDocument item) Walk(item, path + "/items");
        }
    }

    private SchemaDiscoveryField Walk(SchemaObservation node, string path, string schemaPath, string name, string? property, string parent, long eligible)
    {
        var map = Maps.Contains(schemaPath) || node.AdditionalProperties != null;
        var field = new SchemaDiscoveryField(name, path.Length == 0 ? "$" : path, schemaPath, parent, property, node, eligible, map);
        _fields.Add(schemaPath, field);
        if (map)
        {
            var shared = node.AdditionalProperties ?? Merge(node.Properties.Values);
            field.Children.Add(Walk(shared, path + "/*", schemaPath + "/additionalProperties", "*", null, schemaPath, shared.Present));
        }
        else
            foreach (var child in node.Properties.OrderBy(x => x.Key, StringComparer.Ordinal))
                field.Children.Add(Walk(child.Value, path + "/" + SchemaEditorSession.Escape(child.Key),
                    schemaPath + "/properties/" + SchemaEditorSession.Escape(child.Key), child.Key.Length == 0 ? "(empty key)" : child.Key, child.Key, schemaPath, node.Objects));
        if (node.Items != null)
            field.Children.Add(Walk(node.Items, path + "/[]", schemaPath + "/items", "Array item", null, schemaPath, node.Items.Present));
        return field;
    }

    private static SchemaObservation Merge(IEnumerable<SchemaObservation> observations)
    {
        var nodes = observations.ToArray();
        var result = new SchemaObservation
        {
            Present = nodes.Sum(x => x.Present), Objects = nodes.Sum(x => x.Objects),
            Arrays = nodes.Sum(x => x.Arrays), EmptyArrays = nodes.Sum(x => x.EmptyArrays),
            EnumOverflow = nodes.Any(x => x.EnumOverflow)
        };
        foreach (var type in nodes.SelectMany(x => x.Types))
            result.Types[type.Key] = result.Types.GetValueOrDefault(type.Key) + type.Value;
        foreach (var group in nodes.SelectMany(x => x.Properties).GroupBy(x => x.Key, StringComparer.Ordinal))
            result.Properties[group.Key] = Merge(group.Select(x => x.Value));
        var items = nodes.Where(x => x.Items != null).Select(x => x.Items!).ToArray();
        if (items.Length > 0) result.Items = Merge(items);
        var additional = nodes.Where(x => x.AdditionalProperties != null).Select(x => x.AdditionalProperties!).ToArray();
        if (additional.Length > 0)
            result.AdditionalProperties = Merge(nodes.SelectMany(x => x.AdditionalProperties != null ? [x.AdditionalProperties] : x.Properties.Values.AsEnumerable()));
        if (!result.EnumOverflow)
        {
            var values = nodes.SelectMany(x => x.Values).Distinct().Take(21).ToArray();
            if (values.Length > 20) result.EnumOverflow = true;
            else result.Values.AddRange(values);
        }
        return result;
    }

    private static BsonDocument EnsurePath(BsonDocument root, string pointer)
    {
        var current = root;
        if (pointer.Length == 0) return current;
        foreach (var part in pointer[1..].Split('/').Select(x => x.Replace("~1", "/").Replace("~0", "~")))
        {
            if (!current.TryGetValue(part, out var value)) current[part] = value = new BsonDocument();
            if (value is not BsonDocument child) throw new FormatException("The selected path conflicts with an existing tuple or constraint. Edit that branch in the schema editor.");
            current = child;
        }
        return current;
    }

    private static void FillMissing(BsonDocument target, BsonDocument proposal)
    {
        foreach (var entry in proposal)
        {
            if (!target.TryGetValue(entry.Name, out var existing)) target[entry.Name] = entry.Value.DeepClone();
            else if (existing is BsonDocument child && entry.Value is BsonDocument proposed) FillMissing(child, proposed);
            else if (entry.Value is BsonDocument)
                throw new FormatException($"The existing {entry.Name} rule is not an object. Edit that constraint before accepting this shape.");
        }
    }

    private void EnsureAncestorTypes(BsonDocument schema, string pointer)
    {
        var field = Field(pointer);
        while (true)
        {
            var target = EnsurePath(schema, field.SchemaPath);
            if (!target.Contains("bsonType") && field.Observation.Types.Count > 0)
                target["bsonType"] = new BsonArray(field.Observation.Types.Keys);
            if (field.SchemaPath.Length == 0) break;
            field = Field(field.ParentSchemaPath);
        }
    }

    private void UpdateCompletion()
    {
        _complete.Clear();
        Visit(Root);
        bool Visit(SchemaDiscoveryField field)
        {
            var childrenComplete = true;
            foreach (var child in field.Children) childrenComplete &= Visit(child);
            var done = field.Children.Count > 0 ? childrenComplete : Reviewed.Contains(field.SchemaPath);
            if (done) _complete.Add(field.SchemaPath);
            return done;
        }
    }
}

/// <summary>One cached, selectable field, including parent-relative counts and drill-down navigation.</summary>
public sealed record SchemaDiscoveryField(string Name, string DisplayPath, string SchemaPath, string ParentSchemaPath,
    string? Property, SchemaObservation Observation, long Eligible, bool IsMap)
{
    /// <summary>Named children, shared map value, or array item shape.</summary>
    public List<SchemaDiscoveryField> Children { get; } = [];
    /// <summary>Plain-language structural role.</summary>
    public string Kind => IsMap ? "Any-key map" : Observation.Objects > 0 ? "Named fields" : Observation.Arrays > 0 ? "Array" : "Value";
    /// <summary>Preformatted BSON type evidence.</summary>
    public string Types { get; } = string.Join(", ", Observation.Types.Select(x => $"{x.Key}: {x.Value:N0}"));
}
