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
using Microsoft.AspNetCore.Components;

namespace Rms.Risk.Mango.Pivot.UI.Controls;

/// <summary>Tabular display with optional caller-owned hierarchical grouping.</summary>
public partial class TableControl : IDisposable
{
    /// <summary>Optional caller-owned grouping configuration, adapter, commands and notifications.</summary>
    [Parameter] public ITableGroupingAdapter? Grouping { get; set; }

    private ITableGroupingAdapter? _subscribedGrouping;
    private ITableGroupingView? _groupedView;
    private long _groupingRevision = -1;
    private long _requestedGroupingRevision = -1;
    private int _groupingVersion;
    private CancellationTokenSource? _groupingCancellation;
    private bool _disposed;
    private string? _groupingError;
    private bool _groupingBusy;
    private GroupedTableRows? _groupedRows;
    private int _groupSeekRow = 1;
    private string? _groupSeekError;
    private string _groupContext = "";
    private Task OnGroupPositioningErrorAsync(string? message)
    {
        _groupSeekError = message;
        return Task.CompletedTask;
    }
    private int GroupedVisibleCount => _groupedView?.CountVisible((_currentPage - 1) * PageSize, PageSize) ?? 0;
    private int GroupedRootsOnPage => Math.Min(PageSize,
        Math.Max(0, (_groupedView?.RootCount ?? 0) - (_currentPage - 1) * PageSize));

    private async Task SeekGroupedRowAsync(ChangeEventArgs args)
    {
        if (!int.TryParse(args.Value?.ToString(), out var target))
        {
            _groupSeekError = "Enter a valid visible row number.";
            return;
        }
        _groupSeekError = null;
        _groupSeekRow = Math.Clamp(target, 1, Math.Max(1, GroupedVisibleCount));
        if (_groupedRows != null)
            await _groupedRows.SeekAsync(new ChangeEventArgs { Value = _groupSeekRow.ToString() });
    }
    private bool GroupingRequested => Grouping?.Settings.Fields.Count > 0;
    private bool GroupingActive => GroupingRequested && _groupedView?.GroupedColumns?.Count != 0;
    private string? GroupingViewportStyle => GroupingActive
        ? $"max-height:var(--tc-group-page-height,{GroupedRootsOnPage * 32 + 64}px);overflow:auto;overflow-anchor:none"
        : null;

    private void SynchronizeGrouping()
    {
        if (!ReferenceEquals(_subscribedGrouping, Grouping))
        {
            if (_subscribedGrouping != null)
                _subscribedGrouping.Changed -= OnGroupingChangedAsync;
            _groupingCancellation?.Cancel();
            _subscribedGrouping = Grouping;
            _groupingRevision = -1;
            _requestedGroupingRevision = -1;
            _groupedView = null;
            _groupingError = null;
            _groupingBusy = false;
            if (Grouping != null)
                Grouping.Changed += OnGroupingChangedAsync;
        }
        Grouping?.Bind(Items);
        if (GroupingActive)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(PageSize);
            _isTransposed = false;
        }
    }

    private Task OnGroupingChangedAsync() => _disposed ? Task.CompletedTask : InvokeAsync(async () =>
    {
        if (_disposed) return;
        if (Grouping == null || Grouping.Revision != _groupingRevision)
            await ApplyColumnFilterAndSort();
        else
        {
            _groupingVersion++;
            await UpdatePage(_currentPage);
        }
        StateHasChanged();
    });

    private async Task RebuildGroupingAsync(List<int>? matchingRows)
    {
        if (!GroupingRequested)
        {
            _groupedView = null;
            _groupingError = null;
            _groupingRevision = Grouping?.Revision ?? -1;
            return;
        }
        var adapter = Grouping!;
        var revision = adapter.Revision;
        _groupingCancellation?.Cancel();
        _groupingCancellation?.Dispose();
        var cancellation = _groupingCancellation = new();
        _groupingBusy = true;
        _groupingError = null;
        await InvokeAsync(StateHasChanged);
        try
        {
            adapter.Bind(Items);
            var view = await adapter.BuildAsync(matchingRows, CurrentSortColumn, SortMode, cancellation.Token);
            if (!ReferenceEquals(adapter, Grouping) || cancellation.IsCancellationRequested)
                return;
            _groupedView = view;
            _groupSeekRow = 1;
            _groupSeekError = null;
            _groupContext = "";
            if (GroupingActive)
                _isTransposed = false;
            _groupingRevision = adapter.Revision;
            _groupingVersion++;
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested ||
                                                !ReferenceEquals(adapter, Grouping) ||
                                                adapter.Revision != revision)
        {
            _groupedView = null;
        }
        catch (ArgumentException ex)
        {
            Logger.LogError(ex, "Invalid table grouping configuration");
            _groupingError = ex.Message;
            _groupedView = null;
            _groupingRevision = adapter.Revision;
        }
        finally
        {
            _groupingBusy = false;
        }
    }

    private Task ChangeGroupingFields(string[] fields) => Grouping!.SetSettingsAsync(
        Grouping.Settings with { Fields = fields });

    void IDisposable.Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_subscribedGrouping != null)
            _subscribedGrouping.Changed -= OnGroupingChangedAsync;
        _groupingCancellation?.Cancel();
        _groupingCancellation?.Dispose();
        _groupingCancellation = null;
    }
}
