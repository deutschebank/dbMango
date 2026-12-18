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
using System.Globalization;
using System.Text;
using System.Text.Json;
using MongoDB.Bson;
using MongoDB.Bson.IO;
using JsonTokenType = System.Text.Json.JsonTokenType;

namespace Rms.Risk.Mango.Pivot.UI.SchemaEditor;

/// <summary>Owns atomic BSON-preserving edits, pending text and bounded undo history.</summary>
public sealed class SchemaEditorSession
{
    private readonly List<(BsonDocument Document, long State)> _undo = [];
    private readonly List<(BsonDocument Document, long State)> _redo = [];
    private long _nextState;
    private BsonDocument _document = new();
    private string _committedText = "{}";

    /// <summary>Current source, including invalid edits until explicitly applied or discarded.</summary>
    public string Text { get; set; } = "{}";
    /// <summary>Whether source edits have not yet been applied.</summary>
    public bool HasPendingText => Text != _committedText &&
        Text.ReplaceLineEndings("\n") != _committedText.ReplaceLineEndings("\n");
    /// <summary>Whether an earlier edit is available.</summary>
    public bool CanUndo => _undo.Count > 0;
    /// <summary>Whether an undone edit is available.</summary>
    public bool CanRedo => _redo.Count > 0;
    /// <summary>Changes on every committed model transition, including Undo and Redo.</summary>
    public long Revision { get; private set; }
    /// <summary>Identifies a document state and is restored by Undo/Redo for associated review progress.</summary>
    public long StateId { get; private set; }
    /// <summary>A detached snapshot; mutations must go through Edit or Replace.</summary>
    public BsonDocument Snapshot => _document.DeepClone().AsBsonDocument;
    /// <summary>Invalid GUI drafts, keyed by unambiguous node path.</summary>
    public Dictionary<string, string> InputErrors { get; } = new(StringComparer.Ordinal);

    /// <summary>Prevents saves or validation from overlooking pending visual or source edits.</summary>
    public void EnsureReady()
    {
        EnsureNoPendingText();
        if (InputErrors.Count > 0) throw new InvalidOperationException("Repair invalid visual inputs or explicitly discard them before continuing.");
    }

    /// <summary>Removes errors only for a subtree that was explicitly removed or replaced.</summary>
    public void ClearErrors(string pointer)
    {
        foreach (var key in InputErrors.Keys.Where(x => x == pointer || x.StartsWith(pointer + "/", StringComparison.Ordinal)).ToArray())
            InputErrors.Remove(key);
    }

    /// <summary>Renames a property and updates direct required/dependency references without rewriting arbitrary expressions.</summary>
    public void RenameProperty(string mapPointer, string oldName, string newName)
    {
        EnsureNoPendingText();
        if (!mapPointer.EndsWith("/properties", StringComparison.Ordinal)) throw new FormatException("Select a properties map to rename a schema property.");
        if (string.IsNullOrEmpty(newName)) throw new FormatException("Enter a new property name.");
        var root = Snapshot;
        var schemaPointer = mapPointer[..^"/properties".Length];
        var schema = Resolve(root, Segments(schemaPointer)).AsBsonDocument;
        var properties = schema["properties"].AsBsonDocument;
        if (!properties.Contains(oldName) || properties.Contains(newName)) throw new FormatException("Choose an existing property and a new unique name.");
        if (InputErrors.Keys.Any(x => x.StartsWith(mapPointer + "/", StringComparison.Ordinal)))
            throw new InvalidOperationException("Repair invalid property inputs before renaming.");
        schema["properties"] = new BsonDocument(properties.Select(x => new BsonElement(x.Name == oldName ? newName : x.Name, x.Value)));
        RenameRequired(schema);
        if (schema.TryGetValue("dependencies", out var dependencyValue) && dependencyValue is BsonDocument dependencies)
        {
            if (dependencies.Contains(oldName) && dependencies.Contains(newName)) throw new FormatException("A dependency already uses the new name.");
            var updated = new BsonDocument();
            foreach (var dependency in dependencies)
            {
                if (dependency.Value is BsonArray fields)
                    for (var i = 0; i < fields.Count; i++)
                        if (fields[i].IsString && fields[i].AsString == oldName) fields[i] = newName;
                updated[dependency.Name == oldName ? newName : dependency.Name] = dependency.Value;
            }
            schema["dependencies"] = updated;
        }
        Replace(root);
        ClearErrors(mapPointer);

        void RenameRequired(BsonDocument owner)
        {
            if (owner.TryGetValue("required", out var value) && value is BsonArray required)
                for (var i = 0; i < required.Count; i++)
                    if (required[i].IsString && required[i].AsString == oldName) required[i] = newName;
        }
    }

    /// <summary>Serializes exact BSON values using Extended JSON without lossy numeric conversion.</summary>
    public static string Format(BsonValue value) => value.ToJson(new JsonWriterSettings
    {
        Indent = true, OutputMode = JsonOutputMode.CanonicalExtendedJson, MaxSerializationDepth = 128
    });

    /// <summary>Parses source, rejecting duplicate names, excess nesting and oversized input before BSON conversion.</summary>
    public static BsonDocument Parse(string text)
    {
        CheckSize(text);
        using var json = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = 100 });
        if (json.RootElement.ValueKind != JsonValueKind.Object) throw new FormatException("A schema must be an object.");
        CheckDuplicates(json.RootElement);
        return BsonDocument.Parse(text);
    }

    /// <summary>Replaces the schema with one undoable edit; invalid drafts must first be resolved.</summary>
    public void Replace(BsonDocument schema)
    {
        EnsureNoPendingText();
        var detached = Parse(Format(schema));
        if (_document.Equals(detached)) return;
        Remember(_undo, _document, StateId);
        _redo.Clear();
        _document = detached;
        StateId = ++_nextState;
        Revision++;
        SynchronizeText();
    }

    /// <summary>Applies source atomically; parse errors leave both the old model and pending source intact.</summary>
    public void ApplyText()
    {
        if (InputErrors.Count > 0) throw new InvalidOperationException("Repair or discard invalid visual inputs before applying source.");
        var parsed = Parse(Text);
        var formatted = Format(parsed);
        CheckSize(formatted);
        if (!_document.Equals(parsed))
        {
            Remember(_undo, _document, StateId);
            _redo.Clear();
            _document = parsed;
            StateId = ++_nextState;
            Revision++;
        }
        Text = _committedText = formatted;
    }

    /// <summary>Explicitly restores source from the current visual document.</summary>
    public void DiscardText() => SynchronizeText();

    /// <summary>Edits a detached value at an escaped JSON Pointer and commits only a valid result.</summary>
    public void Edit(string pointer, Func<BsonValue, BsonValue> edit)
    {
        EnsureNoPendingText();
        var copy = Snapshot;
        if (pointer.Length == 0)
        {
            if (edit(copy) is not BsonDocument root) throw new FormatException("The schema root must stay an object.");
            Replace(root);
            return;
        }
        var segments = Segments(pointer);
        var parent = Resolve(copy, segments[..^1]);
        var name = segments[^1];
        if (parent is BsonDocument document) document[name] = edit(document[name]);
        else if (parent is BsonArray array) array[int.Parse(name, CultureInfo.InvariantCulture)] = edit(array[int.Parse(name, CultureInfo.InvariantCulture)]);
        else throw new FormatException("The selected parent is not an object or array.");
        Replace(copy);
    }

    /// <summary>Retrieves a detached value at a pointer.</summary>
    public BsonValue At(string pointer) => Resolve(_document, Segments(pointer)).DeepClone();

    /// <summary>Restores the preceding schema, refusing to discard pending source.</summary>
    public void Undo()
    {
        EnsureNoPendingText();
        if (!CanUndo) return;
        InputErrors.Clear();
        Remember(_redo, _document, StateId);
        (_document, StateId) = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        Revision++;
        SynchronizeText();
    }

    /// <summary>Reapplies an undone edit.</summary>
    public void Redo()
    {
        EnsureNoPendingText();
        if (!CanRedo) return;
        InputErrors.Clear();
        Remember(_undo, _document, StateId);
        (_document, StateId) = _redo[^1];
        _redo.RemoveAt(_redo.Count - 1);
        Revision++;
        SynchronizeText();
    }

    /// <summary>Escapes a JSON Pointer segment without interpreting dots or dollar signs.</summary>
    public static string Escape(string segment) => segment.Replace("~", "~0").Replace("/", "~1");

    /// <summary>Locates a node's key (or array item) in committed JSON using UTF-16, LF-normalized editor offsets.</summary>
    public (int Start, int Length) SourceRange(string pointer)
    {
        EnsureNoPendingText();
        var bytes = Encoding.UTF8.GetBytes(_committedText.Replace("\r\n", "\n").Replace('\r', '\n'));
        var reader = new Utf8JsonReader(bytes, new JsonReaderOptions { MaxDepth = 128 });
        reader.Read();
        var start = 0;
        var length = 1;
        foreach (var segment in Segments(pointer))
        {
            var found = false;
            if (reader.TokenType == JsonTokenType.StartObject)
            {
                while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
                {
                    var matches = reader.ValueTextEquals(segment);
                    var keyStart = (int)reader.TokenStartIndex;
                    var keyLength = reader.ValueSpan.Length + 2;
                    reader.Read();
                    if (matches)
                    {
                        start = keyStart; length = keyLength; found = true; break;
                    }
                    reader.Skip();
                }
            }
            else if (reader.TokenType == JsonTokenType.StartArray
                && int.TryParse(segment, NumberStyles.None, CultureInfo.InvariantCulture, out var index))
            {
                var position = 0;
                while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
                {
                    if (position++ == index)
                    {
                        start = (int)reader.TokenStartIndex; length = (int)reader.BytesConsumed - start; found = true; break;
                    }
                    reader.Skip();
                }
            }
            if (!found) throw new FormatException("The selected schema node no longer exists.");
        }
        return (Encoding.UTF8.GetCharCount(bytes.AsSpan(0, start)), Encoding.UTF8.GetCharCount(bytes.AsSpan(start, length)));
    }

    private void EnsureNoPendingText()
    {
        if (HasPendingText) throw new InvalidOperationException("Validate pending JSON edits or undo them in the editor before continuing.");
    }

    private void SynchronizeText() => Text = _committedText = Format(_document);

    private static void CheckSize(string text)
    {
        if (text.Length > 2_000_000 || Encoding.UTF8.GetByteCount(text) > 2_000_000)
            throw new FormatException("Schema source or canonical export exceeds the 2 MB UTF-8 editor limit.");
    }

    private static void Remember(List<(BsonDocument Document, long State)> history, BsonDocument document, long state)
    {
        history.Add((document.DeepClone().AsBsonDocument, state));
        if (history.Count > 40) history.RemoveAt(0);
    }

    private static string[] Segments(string pointer) => pointer.Length == 0 ? [] :
        pointer.StartsWith('/') ? pointer[1..].Split('/').Select(x => x.Replace("~1", "/").Replace("~0", "~")).ToArray() :
        throw new FormatException("Invalid JSON Pointer.");

    private static BsonValue Resolve(BsonValue value, string[] segments)
    {
        foreach (var segment in segments)
            value = value switch
            {
                BsonDocument document => document[segment],
                BsonArray array => array[int.Parse(segment, CultureInfo.InvariantCulture)],
                _ => throw new FormatException("The selected schema node no longer exists.")
            };
        return value;
    }

    private static void CheckDuplicates(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in element.EnumerateObject())
            {
                if (!names.Add(property.Name)) throw new FormatException($"Duplicate property '{property.Name}'.");
                CheckDuplicates(property.Value);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
            foreach (var item in element.EnumerateArray()) CheckDuplicates(item);
    }
}
