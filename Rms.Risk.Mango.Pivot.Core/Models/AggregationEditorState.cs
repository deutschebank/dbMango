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
using MongoDB.Bson.Serialization.Attributes;

namespace Rms.Risk.Mango.Pivot.Core.Models;

/// <summary>Source syntax of a visual aggregation template.</summary>
public enum AggregationSyntax
{
    /// <summary>MongoDB JSON pipeline.</summary>
    Json,
    /// <summary>Aggregation for Humans script.</summary>
    Afh
}

/// <summary>Persisted, unresolved editor state. Does not contain query results.</summary>
[BsonIgnoreExtraElements]
public sealed class AggregationEditorState
{
    /// <summary>Storage format version.</summary>
    public int Version { get; set; } = 1;
    /// <summary>Collection used when formatting AFH.</summary>
    public string Collection { get; set; } = "";
    /// <summary>Last exported enabled template.</summary>
    public string ExportedText { get; set; } = "";
    /// <summary>Syntax of the last exported template.</summary>
    public AggregationSyntax Syntax { get; set; }
    /// <summary>Ordered stage templates, including disabled stages.</summary>
    public List<AggregationEditorStage> Stages { get; set; } = [];
    /// <summary>Creates an isolated editable copy.</summary>
    public AggregationEditorState Clone() => new()
    {
        Version = Version, Collection = Collection, ExportedText = ExportedText, Syntax = Syntax,
        Stages = Stages.Select(x => x.Clone()).ToList()
    };
}

/// <summary>A stage template with stable identity and nested pipelines.</summary>
[BsonIgnoreExtraElements]
public sealed class AggregationEditorStage
{
    /// <summary>Stable identity across moves and edits.</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    /// <summary>Whether this stage is included in execution.</summary>
    public bool Enabled { get; set; } = true;
    /// <summary>Unresolved complete stage source.</summary>
    public string Text { get; set; } = "";
    /// <summary>Source syntax.</summary>
    public AggregationSyntax Syntax { get; set; }
    /// <summary>Nested pipeline templates keyed by JSON pointer.</summary>
    public Dictionary<string, List<AggregationEditorStage>> Pipelines { get; set; } = [];
    /// <summary>Creates an isolated editable copy.</summary>
    public AggregationEditorStage Clone() => new()
    {
        Id = Id, Enabled = Enabled, Text = Text, Syntax = Syntax,
        Pipelines = Pipelines.ToDictionary(x => x.Key, x => x.Value.Select(s => s.Clone()).ToList())
    };
}
