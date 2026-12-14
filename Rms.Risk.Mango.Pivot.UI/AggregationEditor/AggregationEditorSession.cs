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
using Rms.Risk.Mango.Pivot.Core.Models;

namespace Rms.Risk.Mango.Pivot.UI.AggregationEditor;

/// <summary>Shared history and atomic edits for the visual document.</summary>
public sealed class AggregationEditorSession(AggregationEditorState document)
{
    private readonly Stack<AggregationEditorState> _undo = new();
    private readonly Stack<AggregationEditorState> _redo = new();
    /// <summary>The current unresolved document.</summary>
    public AggregationEditorState Document { get; private set; } = document.Clone();
    /// <summary>Monotonically increasing content revision.</summary>
    public long Revision { get; private set; }
    /// <summary>Whether undo is available.</summary>
    public bool CanUndo => _undo.Count > 0;
    /// <summary>Whether redo is available.</summary>
    public bool CanRedo => _redo.Count > 0;
    /// <summary>Applies an edit to an isolated draft.</summary>
    public void Edit(Action<AggregationEditorState> edit)
    {
        var next = Document.Clone();
        edit(next);
        _undo.Push(Document);
        _redo.Clear();
        Document = next;
        Revision++;
    }
    /// <summary>Restores the previous content state.</summary>
    public void Undo() { if (CanUndo) { _redo.Push(Document); Document = _undo.Pop(); Revision++; } }
    /// <summary>Reapplies an undone edit.</summary>
    public void Redo() { if (CanRedo) { _undo.Push(Document); Document = _redo.Pop(); Revision++; } }
    /// <summary>Moves a stage into a root or nested pipeline, rejecting cycles.</summary>
    public void Move(string id, string ownerId, string branch, int index)
    {
        Edit(state =>
        {
            var source = FindList(state.Stages, id) ?? throw new ArgumentException("Stage no longer exists.");
            var stage = source.Single(s => s.Id == id);
            if (AggregationDocument.All([stage]).Any(s => s.Id == ownerId))
                throw new ArgumentException("A stage cannot be moved into itself or its descendants.");
            var target = ownerId.Length == 0 ? state.Stages
                : AggregationDocument.All(state.Stages).Single(s => s.Id == ownerId).Pipelines[branch];
            var old = source.IndexOf(stage);
            if (source == target && old < index) index--;
            source.Remove(stage);
            target.Insert(Math.Clamp(index, 0, target.Count), stage);
            ValidatePlacement(state);
        });
    }
    /// <summary>Inserts a palette stage atomically, rejecting invalid placement.</summary>
    public void Insert(AggregationEditorStage stage, string ownerId, string branch, int index)
    {
        Edit(state =>
        {
            var target = ownerId.Length == 0 ? state.Stages
                : AggregationDocument.All(state.Stages).Single(s => s.Id == ownerId).Pipelines[branch];
            target.Insert(Math.Clamp(index, 0, target.Count), stage.Clone());
            ValidatePlacement(state);
        });
    }
    private static void ValidatePlacement(AggregationEditorState state)
    {
        if (AggregationDocument.Enabled(state.Stages).Any(s => AggregationDocument.Placeholders(s.Text).Count > 0)) return;
        var json = AggregationDocument.Export(state, AggregationSyntax.Json);
        var normalized = MongoDB.Bson.Serialization.BsonSerializer.Deserialize<BsonArray>(json)
            .ToJson(new() { OutputMode = MongoDB.Bson.IO.JsonOutputMode.RelaxedExtendedJson });
        Rms.Risk.Mango.Language.LanguageParser.ParseAggregationJsonToAST(state.Collection, normalized)
            .ValidateForExecution(allowWrites: true, allowChangeStreams: true);
    }
    /// <summary>Finds a stage's owning list.</summary>
    public static List<AggregationEditorStage>? FindList(List<AggregationEditorStage> stages, string id)
    {
        if (stages.Any(s => s.Id == id)) return stages;
        foreach (var child in stages.SelectMany(s => s.Pipelines.Values))
            if (FindList(child, id) is { } found) return found;
        return null;
    }
}
