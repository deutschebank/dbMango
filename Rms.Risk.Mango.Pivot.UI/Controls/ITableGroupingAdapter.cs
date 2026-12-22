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
using Rms.Risk.Mango.Pivot.Core;

namespace Rms.Risk.Mango.Pivot.UI.Controls;

/// <summary>Presentation-only grouping settings. Field names identify original, not renamed, fields.</summary>
public sealed record TableGroupingSettings
{
    /// <summary>Ordered grouping field identities.</summary>
    public IReadOnlyList<string> Fields { get; init; } = Array.Empty<string>();
    /// <summary>Hide grouped-key text in detail rows; raw values remain accessible.</summary>
    public bool HideRepeatedKeys { get; init; }
    /// <summary>Expansion state used when establishing a new hierarchy.</summary>
    public bool InitialExpanded { get; init; }
    /// <summary>Show the field-selection editor.</summary>
    public bool ShowEditor { get; init; } = true;
}

/// <summary>A selectable field with its returned column position.</summary>
public sealed record TableGroupingField(string Id, string Label, int Column);

/// <summary>A group header or an original detail-row index.</summary>
public readonly record struct TableGroupingEntry(int Group, int SourceRow, int Depth)
{
    /// <summary>Whether this entry is a synthetic header rather than a source row.</summary>
    public bool IsGroup => SourceRow < 0;
}

/// <summary>An individual or bulk expansion notification; null Group means all filtered groups.</summary>
public sealed record TableGroupExpansion(int? Group, bool Expanded)
{
    /// <summary>Stable typed-key identity for an individual group; null for bulk changes.</summary>
    public string? Path { get; init; }
}

/// <summary>A window-addressable grouping view. All detail indices refer to the unmodified source.</summary>
public interface ITableGroupingView
{
    /// <summary>A representative original row for group column styling, or -1 when unavailable.</summary>
    int GetSourceRow(int group) => -1;
    /// <summary>Effective grouping columns after pruning, or null when the adapter does not report them.</summary>
    IReadOnlyList<int>? GroupedColumns => null;
    /// <summary>Number of top-level groups.</summary>
    int RootCount { get; }
    /// <summary>Count visible entries for a page of roots.</summary>
    int CountVisible(int firstRoot, int rootCount);
    /// <summary>Read only the requested visible window within a page of roots.</summary>
    IReadOnlyList<TableGroupingEntry> GetWindow(int firstRoot, int rootCount, int start, int count);
    /// <summary>Get the label of a header.</summary>
    string GetLabel(int group);
    /// <summary>Ancestor labels for context when the header has scrolled out of view.</summary>
    string GetContext(int group);
    /// <summary>Get its grouping column position.</summary>
    int GetColumn(int group);
    /// <summary>Get expansion state.</summary>
    bool IsExpanded(int group);
    /// <summary>Get summaries using the existing totals semantics.</summary>
    IMinMaxCache GetTotals(int group);
    /// <summary>Toggle one group and await notifications.</summary>
    Task ToggleAsync(int group);
}

/// <summary>
/// Caller-owned grouping configuration, commands, notifications and data adapter.
/// Use a separate instance per table. Null on TableControl preserves its flat behavior.
/// </summary>
public interface ITableGroupingAdapter
{
    /// <summary>Current presentation settings.</summary>
    TableGroupingSettings Settings { get; }
    /// <summary>Changes when settings/source invalidate the index, but not when expansion changes.</summary>
    long Revision { get; }
    /// <summary>Available keys after binding the source.</summary>
    IReadOnlyList<TableGroupingField> AvailableFields { get; }
    /// <summary>Awaitable refresh notification. Subscribers must detach when no longer used.</summary>
    event Func<Task>? Changed;
    /// <summary>Optional awaited settings notification for caller persistence/binding.</summary>
    Func<TableGroupingSettings, Task>? SettingsChanged { get; set; }
    /// <summary>Optional awaited individual/bulk expansion notification.</summary>
    Func<TableGroupExpansion, Task>? ExpansionChanged { get; set; }
    /// <summary>Bind the displayed data and, when available, its executed Pivot definition.</summary>
    void Bind(IPivotedData source, PivotDefinition? definition = null);
    /// <summary>Update caller/editor settings through the same path.</summary>
    Task SetSettingsAsync(TableGroupingSettings settings);
    /// <summary>Invalidate after same-instance data edits.</summary>
    Task InvalidateAsync();
    /// <summary>Expand every filtered group, including other pages.</summary>
    Task ExpandAllAsync();
    /// <summary>Collapse every filtered group, including other pages.</summary>
    Task CollapseAllAsync();
    /// <summary>Build a view without copying any cells. Matching rows retain source indices.</summary>
    Task<ITableGroupingView> BuildAsync(IReadOnlyList<int>? matchingRows, string? sortColumn,
        TableControl.SortModeType sortMode, CancellationToken cancellationToken);
}
