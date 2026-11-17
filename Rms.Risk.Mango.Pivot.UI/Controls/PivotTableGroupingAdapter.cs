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
using System.Collections;
using System.Globalization;
using System.Text.Json;
using Rms.Risk.Mango.Pivot.Core;

namespace Rms.Risk.Mango.Pivot.UI.Controls;

/// <summary>Zero-cell-copy grouping for pivot results, with summaries matching MinMaxCache.</summary>
public sealed class PivotTableGroupingAdapter : ITableGroupingAdapter
{
    private IPivotedData? _source;
    private PivotDefinition? _definition;
    private string[] _keySignature = [];
    private string[] _dataSignature = [];
    private PivotTypeEnum? _pivotTypeSignature;
    private bool _expanded;
    private sealed record ExpansionState(object?[] Values, bool Expanded);
    private readonly Dictionary<int, List<ExpansionState>> _expansion = [];
    private GroupingView? _view;
    private long _revision;
    private int _sourceCount = -1;

    /// <summary>Create an adapter; a table may bind the source/definition later.</summary>
    public PivotTableGroupingAdapter(IPivotedData? source = null, PivotDefinition? definition = null)
    {
        if (source != null)
            Bind(source, definition);
    }

    /// <inheritdoc />
    public TableGroupingSettings Settings { get; private set; } = new();
    /// <inheritdoc />
    public long Revision => _revision;
    /// <inheritdoc />
    public IReadOnlyList<TableGroupingField> AvailableFields { get; private set; } = [];
    /// <inheritdoc />
    public event Func<Task>? Changed;
    /// <inheritdoc />
    public Func<TableGroupingSettings, Task>? SettingsChanged { get; set; }
    /// <inheritdoc />
    public Func<TableGroupExpansion, Task>? ExpansionChanged { get; set; }

    /// <inheritdoc />
    public void Bind(IPivotedData source, PivotDefinition? definition = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        definition ??= _definition;
        if (ReferenceEquals(_source, source) && ReferenceEquals(_definition, definition) &&
            _sourceCount == source.Count &&
            _pivotTypeSignature == definition?.PivotType &&
            _keySignature.SequenceEqual(definition?.KeyFields ?? []) &&
            _dataSignature.SequenceEqual(definition?.DataFields ?? []))
            return;

        _source = source;
        _sourceCount = source.Count;
        _definition = definition;
        _pivotTypeSignature = definition?.PivotType;
        _keySignature = definition?.KeyFields.ToArray() ?? [];
        _dataSignature = definition?.DataFields.ToArray() ?? [];
        AvailableFields = ResolveAvailableFields(source);
        _revision++;
        _view = null;
    }

    private TableGroupingField[] ResolveAvailableFields(IPivotedData source)
    {
        var fields = ResolveFields(source, _keySignature).ToList();
        if (_definition?.PivotType == PivotTypeEnum.CustomQuery)
        {
            var dataColumns = ResolveFields(source, _dataSignature).Select(f => f.Column).ToHashSet();
            var map = (source as ArrayBasedPivotData)?.HeadersMap;
            foreach (var header in source.Headers)
            {
                var id = map?.FirstOrDefault(x => x.DesplayHeader == header).OrigHeader;
                var field = ResolveFields(source, [string.IsNullOrEmpty(id) ? header : id]).Single();
                if (!dataColumns.Contains(field.Column) && fields.All(f => f.Column != field.Column))
                    fields.Add(field);
            }
        }
        return fields.ToArray();
    }

    private static string KeyIdentity(string id) =>
        (id.StartsWith("_id.", StringComparison.Ordinal) ? id[4..] : id).Replace(".", " ");

    private static TableGroupingField[] ResolveFields(IPivotedData source, IEnumerable<string> fields)
    {
        var headers = source.Headers.ToArray();
        var map = (source as ArrayBasedPivotData)?.HeadersMap;
        var result = new List<TableGroupingField>();
        foreach (var id in fields)
        {
            var returned = KeyIdentity(id);
            var aliases = map?.Where(x => KeyIdentity(x.OrigHeader).Equals(returned, StringComparison.OrdinalIgnoreCase))
                .Select(x => x.DesplayHeader).ToArray() ?? [];
            var positions = Enumerable.Range(0, headers.Length).Where(i =>
                aliases.Length > 0
                    ? aliases.Contains(headers[i], StringComparer.OrdinalIgnoreCase)
                    : KeyIdentity(headers[i]).Equals(returned, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (positions.Length > 1)
                throw new ArgumentException($"Grouping field '{id}' maps to more than one returned column.");
            if (positions.Length == 1)
                result.Add(new(id, headers[positions[0]], positions[0]));
        }
        return result.ToArray();
    }

    /// <inheritdoc />
    public async Task SetSettingsAsync(TableGroupingSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.Fields.Any(string.IsNullOrWhiteSpace) ||
            settings.Fields.Distinct(StringComparer.Ordinal).Count() != settings.Fields.Count)
            throw new ArgumentException("Grouping fields must be nonempty and unique.", nameof(settings));
        settings = settings with
        {
            Fields = settings.Fields.Select(id => ResolveKey(id)?.Id ?? id).ToArray()
        };
        if (settings.Fields.Distinct(StringComparer.Ordinal).Count() != settings.Fields.Count)
            throw new ArgumentException("Grouping fields must identify distinct returned columns.", nameof(settings));
        var hierarchyChanged = !Settings.Fields.SequenceEqual(settings.Fields) ||
                               Settings.InitialExpanded != settings.InitialExpanded;
        Settings = settings with { Fields = Array.AsReadOnly(settings.Fields.ToArray()) };
        if (hierarchyChanged)
        {
            _expanded = settings.InitialExpanded;
            _expansion.Clear();
        }
        _revision++;
        _view = null;
        if (SettingsChanged != null)
            await SettingsChanged(Settings);
        await NotifyAsync();
    }

    internal TableGroupingField? ResolveKey(string id) =>
        AvailableFields.SingleOrDefault(f => f.Id == id) ??
        AvailableFields.SingleOrDefault(f => KeyIdentity(f.Id) == KeyIdentity(id));

    /// <inheritdoc />
    public async Task InvalidateAsync()
    {
        if (_source != null)
            AvailableFields = ResolveAvailableFields(_source);
        _revision++;
        _view = null;
        await NotifyAsync();
    }

    /// <inheritdoc />
    public Task ExpandAllAsync() => SetExpandedAsync(true);
    /// <inheritdoc />
    public Task CollapseAllAsync() => SetExpandedAsync(false);

    private async Task SetExpandedAsync(bool expanded)
    {
        _expanded = expanded;
        _expansion.Clear();
        _view?.UpdateVisibility();
        if (ExpansionChanged != null)
            await ExpansionChanged(new(null, expanded));
        await NotifyAsync();
    }

    private async Task NotifyAsync()
    {
        if (Changed == null)
            return;
        foreach (var handler in Changed.GetInvocationList().Cast<Func<Task>>())
            await handler();
    }

    /// <inheritdoc />
    public async Task<ITableGroupingView> BuildAsync(IReadOnlyList<int>? matchingRows, string? sortColumn,
        TableControl.SortModeType sortMode, CancellationToken cancellationToken)
    {
        var source = _source ?? throw new InvalidOperationException("Bind a source before grouping.");
        var keys = Settings.Fields.Select(id => ResolveKey(id) ??
            throw new ArgumentException($"Grouping field '{id}' is not present in the returned pivot. Update grouping settings or supply a custom adapter.")).ToArray();
        if (keys.Select(k => k.Column).Distinct().Count() != keys.Length)
            throw new ArgumentException("Grouping fields must identify distinct returned columns.");
        if (keys.Length == 0)
            throw new InvalidOperationException("Select at least one grouping field.");
        var resolvedDataFields = ResolveFields(source, _dataSignature);
        var missingDataFields = _dataSignature.Except(resolvedDataFields.Select(f => f.Id), StringComparer.Ordinal).ToArray();
        if (missingDataFields.Length > 0)
            throw new ArgumentException($"Pivot data fields cannot be mapped to returned columns: {string.Join(", ", missingDataFields)}. Supply a custom grouping adapter for transformed results.");
        var dataFields = resolvedDataFields
            .Where(f => !AvailableFields.Any(k => k.Column == f.Column)).Select(f => f.Label).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (_definition?.PivotType == PivotTypeEnum.CustomQuery)
        {
            var keyColumns = ResolveFields(source, _keySignature).Select(f => f.Column)
                .Concat(keys.Select(k => k.Column)).ToHashSet();
            foreach (var (name, column) in source.GetColumnPositions())
                if (!keyColumns.Contains(column) && NumericColumnSampling.IsNumeric(source, column))
                    dataFields.Add(name);
        }
        var revision = _revision;
        var rows = new int[matchingRows?.Count ?? source.Count];
        for (var i = 0; i < rows.Length; i++)
        {
            rows[i] = matchingRows?[i] ?? i;
            if (rows[i] < 0 || rows[i] >= source.Count)
                throw new ArgumentOutOfRangeException(nameof(matchingRows), "A matching row is outside the bound source.");
        }
        var columns = source.GetColumnPositions();
        var sortPosition = sortColumn != null && columns.TryGetValue(sortColumn, out var pos) ? pos : -1;
        var sortKey = Array.FindIndex(keys, k => k.Column == sortPosition);
        var descending = sortMode is TableControl.SortModeType.Descending or TableControl.SortModeType.DescendingAbsolute;
        var absolute = sortMode is TableControl.SortModeType.AscendingAbsolute or TableControl.SortModeType.DescendingAbsolute;

        int Compare(int left, int right)
        {
            foreach (var key in keys)
            {
                var comparison = CompareValues(source.Get(key.Column, left), source.Get(key.Column, right));
                if (comparison != 0)
                    return comparison;
            }
            if (sortPosition >= 0 && sortKey < 0 && sortMode != TableControl.SortModeType.NoSort)
            {
                var comparison = CompareValues(source.Get(sortPosition, left), source.Get(sortPosition, right), absolute);
                if (comparison != 0)
                    return descending ? -Math.Sign(comparison) : comparison;
            }
            return left.CompareTo(right);
        }

        // A cooperative merge sort keeps source getters on the renderer's context.
        var scratch = new int[rows.Length];
        long work = 0;
        async Task SortRowsAsync()
        {
            for (long width = 1; width < rows.Length; width *= 2)
            {
                for (long begin = 0; begin < rows.Length; begin += width * 2)
                {
                    var mid = (int)Math.Min(begin + width, rows.Length);
                    var end = (int)Math.Min(begin + width * 2, rows.Length);
                    var left = (int)begin;
                    var right = mid;
                    for (var dest = (int)begin; dest < end; dest++)
                    {
                        scratch[dest] = left < mid && (right >= end || Compare(rows[left], rows[right]) <= 0)
                            ? rows[left++] : rows[right++];
                        if ((++work & 65535) == 0)
                        {
                            cancellationToken.ThrowIfCancellationRequested();
                            await Task.Yield();
                        }
                    }
                }
                (rows, scratch) = (scratch, rows);
            }
        }
        await SortRowsAsync();
        var depth = 0;
        for (var i = 1; i < rows.Length && depth < keys.Length; i++)
        {
            var shared = 0;
            while (shared < keys.Length &&
                   CompareValues(source.Get(keys[shared].Column, rows[i - 1]), source.Get(keys[shared].Column, rows[i])) == 0)
                shared++;
            depth = Math.Max(depth, shared);
            if ((i & 65535) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await Task.Yield();
            }
        }
        if (rows.Length > 0 && depth < keys.Length)
        {
            keys = keys[..depth];
            sortKey = Array.FindIndex(keys, k => k.Column == sortPosition);
            await SortRowsAsync();
        }
        cancellationToken.ThrowIfCancellationRequested();
        var view = new GroupingView(this, source, rows, keys, dataFields);
        await view.InitializeAsync(sortColumn, sortPosition, descending, absolute, sortMode, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (revision != _revision || !ReferenceEquals(source, _source))
            throw new OperationCanceledException("Grouping settings changed while building the view.", cancellationToken);
        _view = view;
        return view;
    }

    private static int CompareValues(object? left, object? right, bool absolute = false)
    {
        if (ReferenceEquals(left, right)) return 0;
        if (left == null) return -1;
        if (right == null) return 1;
        if (absolute && TableControl.IsNumeric(left) && TableControl.IsNumeric(right))
            return Math.Abs(Convert.ToDouble(left, CultureInfo.InvariantCulture))
                .CompareTo(Math.Abs(Convert.ToDouble(right, CultureInfo.InvariantCulture)));
        var typeOrder = string.CompareOrdinal(left.GetType().FullName, right.GetType().FullName);
        if (typeOrder != 0) return typeOrder;
        if (left is string a && right is string b) return string.CompareOrdinal(a, b);
        if (left is IComparable comparable) return comparable.CompareTo(right);
        if (left.Equals(right)) return 0;
        throw new ArgumentException($"Grouping values of type {left.GetType().Name} must implement IComparable.");
    }

    private sealed class GroupingView(
        PivotTableGroupingAdapter owner, IPivotedData source, int[] rows,
        TableGroupingField[] keys, HashSet<string> dataFields) : ITableGroupingView
    {
        private struct Node
        {
            public int Start, End, Depth, Parent, Child, Children, Visible, Prefix;
            public bool Expanded;
        }

        private readonly List<Node> _nodes = [];
        private readonly Dictionary<int, IMinMaxCache> _summaries = [];
        private readonly Queue<int> _summaryOrder = [];
        public IReadOnlyList<int> GroupedColumns { get; } = keys.Select(k => k.Column).ToArray();
        public int RootCount { get; private set; }

        public async Task InitializeAsync(string? sortColumn, int sortPosition, bool descending, bool absolute,
            TableControl.SortModeType sortMode, CancellationToken token)
        {
            if (keys.Length == 0)
                return;
            await AddChildrenAsync(0, rows.Length, 0, -1, token);
            RootCount = _nodes.Count;
            for (var n = 0; n < _nodes.Count; n++)
            {
                var node = _nodes[n];
                if (node.Depth + 1 < keys.Length)
                {
                    node.Child = _nodes.Count;
                    await AddChildrenAsync(node.Start, node.End, node.Depth + 1, n, token);
                    node.Children = _nodes.Count - node.Child;
                    _nodes[n] = node;
                }
                if ((n & 4095) == 0)
                {
                    token.ThrowIfCancellationRequested();
                    await Task.Yield();
                }
            }
            // Membership remains in raw-key order; sibling display order is a separate permutation.
            _order = Enumerable.Range(0, _nodes.Count).ToArray();
            double?[]? sums = null;
            if (sortPosition >= 0 && sortColumn != null && dataFields.Contains(sortColumn) &&
                sortMode != TableControl.SortModeType.NoSort)
            {
                sums = new double?[_nodes.Count];
                long work = 0;
                for (var n = 0; n < _nodes.Count; n++)
                {
                    var node = _nodes[n];
                    for (var i = node.Start; i < node.End; i++)
                    {
                        var value = source.Get(sortPosition, rows[i]);
                        if (MinMaxCache.IsNumeric(value))
                            sums[n] = (sums[n] ?? 0) + Convert.ToDouble(value, CultureInfo.InvariantCulture);
                        if ((++work & 65535) == 0)
                        {
                            token.ThrowIfCancellationRequested();
                            await Task.Yield();
                        }
                    }
                }
            }
            void SortChildren(int first, int count)
            {
                if (count < 2 || sums == null)
                    return;
                var sortable = Enumerable.Range(first, count).Select(i => _order[i])
                    .Where(id => sums[id].HasValue).ToArray();
                Array.Sort(sortable, Comparer<int>.Create((a, b) =>
                {
                    var left = sums[a]!.Value;
                    var right = sums[b]!.Value;
                    var comparison = (absolute ? Math.Abs(left) : left).CompareTo(absolute ? Math.Abs(right) : right);
                    return comparison == 0 ? a.CompareTo(b) : descending ? -Math.Sign(comparison) : comparison;
                }));
                var next = 0;
                for (var i = first; i < first + count; i++)
                    if (sums[_order[i]].HasValue)
                        _order[i] = sortable[next++];
            }
            SortChildren(0, RootCount);
            for (var n = 0; n < _nodes.Count; n++)
            {
                SortChildren(_nodes[n].Child, _nodes[n].Children);
                if ((n & 4095) == 0)
                {
                    token.ThrowIfCancellationRequested();
                    await Task.Yield();
                }
            }
            UpdateVisibility();
            if (owner._expansion.Count > 0)
            {
                for (var n = 0; n < _nodes.Count; n++)
                {
                    if (owner._expansion.TryGetValue(PathHash(n), out var states))
                    {
                        var node = _nodes[n];
                        var state = states.FirstOrDefault(s => Matches(n, s.Values));
                        if (state != null)
                        {
                            node.Expanded = state.Expanded;
                            _nodes[n] = node;
                        }
                    }
                    if ((n & 4095) == 0)
                    {
                        token.ThrowIfCancellationRequested();
                        await Task.Yield();
                    }
                }
            }
            Recount();
        }

        private int[] _order = [];

        private async Task AddChildrenAsync(int start, int end, int depth, int parent, CancellationToken token)
        {
            var column = keys[depth].Column;
            while (start < end)
            {
                var next = start + 1;
                while (next < end && CompareValues(source.Get(column, rows[start]), source.Get(column, rows[next])) == 0)
                {
                    next++;
                    if ((next & 65535) == 0)
                    {
                        token.ThrowIfCancellationRequested();
                        await Task.Yield();
                    }
                }
                _nodes.Add(new() { Start = start, End = next, Depth = depth, Parent = parent, Expanded = owner._expanded });
                start = next;
                if ((_nodes.Count & 65535) == 0)
                {
                    token.ThrowIfCancellationRequested();
                    await Task.Yield();
                }
            }
        }

        public void UpdateVisibility()
        {
            for (var i = 0; i < _nodes.Count; i++)
            {
                var node = _nodes[i];
                node.Expanded = owner._expanded;
                _nodes[i] = node;
            }
            Recount();
        }

        private void Recount()
        {
            for (var i = _nodes.Count - 1; i >= 0; i--)
            {
                var node = _nodes[i];
                var descendants = node.Children == 0 ? node.End - node.Start : PrefixChildren(node.Child, node.Children);
                node.Visible = checked(1 + (node.Expanded ? descendants : 0));
                _nodes[i] = node;
            }
            PrefixChildren(0, RootCount);
        }

        private int PrefixChildren(int first, int count)
        {
            var total = 0;
            for (var i = first; i < first + count; i++)
            {
                var id = _order[i];
                var node = _nodes[id];
                total = checked(total + node.Visible);
                node.Prefix = total;
                _nodes[id] = node;
            }
            return total;
        }

        private int Prefix(int orderIndex) => orderIndex < 0 ? 0 : _nodes[_order[orderIndex]].Prefix;

        public int CountVisible(int firstRoot, int rootCount)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(firstRoot);
            ArgumentOutOfRangeException.ThrowIfNegative(rootCount);
            var end = Math.Min(RootCount, firstRoot + rootCount);
            return firstRoot >= end ? 0 : Prefix(end - 1) - Prefix(firstRoot - 1);
        }

        public IReadOnlyList<TableGroupingEntry> GetWindow(int firstRoot, int rootCount, int start, int count)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(start);
            ArgumentOutOfRangeException.ThrowIfNegative(count);
            var total = CountVisible(firstRoot, rootCount);
            var result = new List<TableGroupingEntry>(Math.Min(count, Math.Max(0, total - start)));
            for (var offset = start; offset < total && result.Count < count; offset++)
                result.Add(Find(0, RootCount, offset + Prefix(firstRoot - 1)));
            return result;
        }

        private TableGroupingEntry Find(int first, int count, int offset)
        {
            while (true)
            {
                var low = first;
                var high = first + count - 1;
                while (low < high)
                {
                    var mid = low + (high - low) / 2;
                    if (Prefix(mid) > offset) high = mid;
                    else low = mid + 1;
                }
                var id = _order[low];
                var node = _nodes[id];
                offset -= low == first ? 0 : Prefix(low - 1);
                if (offset == 0) return new(id, -1, node.Depth);
                offset--;
                if (node.Children == 0)
                    return new(id, rows[node.Start + offset], node.Depth + 1);
                first = node.Child;
                count = node.Children;
            }
        }

        public string GetLabel(int group) =>
            TableControl.ConvertToString(source.Get(GetColumn(group), rows[_nodes[group].Start]), null);
        public string GetContext(int group)
        {
            var labels = new List<string>();
            for (var id = group; id >= 0; id = _nodes[id].Parent)
                labels.Add($"{keys[_nodes[id].Depth].Label}: {GetLabel(id)}");
            labels.Reverse();
            return string.Join(" / ", labels);
        }
        public int GetSourceRow(int group) => rows[_nodes[group].Start];
        public int GetColumn(int group) => keys[_nodes[group].Depth].Column;
        public bool IsExpanded(int group) => _nodes[group].Expanded;

        public IMinMaxCache GetTotals(int group)
        {
            if (_summaries.TryGetValue(group, out var cached)) return cached;
            var node = _nodes[group];
            var cache = new MinMaxCache();
            cache.Update(source, new RowRange(rows, node.Start, node.End));
            IMinMaxCache totals = new Summary(cache, dataFields);
            if (_summaries.Count == 64) _summaries.Remove(_summaryOrder.Dequeue());
            _summaries.Add(group, totals);
            _summaryOrder.Enqueue(group);
            return totals;
        }

        public async Task ToggleAsync(int group)
        {
            var node = _nodes[group];
            node.Expanded = !node.Expanded;
            _nodes[group] = node;
            var hash = PathHash(group);
            if (!owner._expansion.TryGetValue(hash, out var states))
                owner._expansion.Add(hash, states = []);
            states.RemoveAll(s => Matches(group, s.Values));
            var values = new object?[node.Depth + 1];
            for (var depth = 0; depth < values.Length; depth++)
                values[depth] = source.Get(keys[depth].Column, rows[node.Start]);
            states.Add(new(values, node.Expanded));
            Recount();
            if (owner.ExpansionChanged != null)
                await owner.ExpansionChanged(new(group, node.Expanded) { Path = Path(group) });
            await owner.NotifyAsync();
        }

        private int PathHash(int group)
        {
            var node = _nodes[group];
            var hash = new HashCode();
            hash.Add(node.Depth);
            for (var depth = 0; depth <= node.Depth; depth++)
            {
                var value = source.Get(keys[depth].Column, rows[node.Start]);
                hash.Add(value?.GetType());
                hash.Add(value);
            }
            return hash.ToHashCode();
        }

        private bool Matches(int group, object?[] values)
        {
            var node = _nodes[group];
            if (values.Length != node.Depth + 1) return false;
            for (var depth = 0; depth < values.Length; depth++)
                if (CompareValues(values[depth], source.Get(keys[depth].Column, rows[node.Start])) != 0)
                    return false;
            return true;
        }

        private string Path(int group)
        {
            var values = new List<string>();
            for (var id = group; id >= 0; id = _nodes[id].Parent)
            {
                var value = source.Get(GetColumn(id), rows[_nodes[id].Start]);
                values.Add(JsonSerializer.Serialize(new[]
                {
                    value?.GetType().FullName,
                    value == null ? null : JsonSerializer.Serialize(value, value.GetType())
                }));
            }
            return JsonSerializer.Serialize(values);
        }
    }

    private sealed class Summary(IMinMaxCache cache, HashSet<string> fields) : IMinMaxCache
    {
        public MinMax? TryGet(string columnName) => fields.Contains(columnName) ? cache.TryGet(columnName) : null;
    }

    private sealed class RowRange(int[] rows, int start, int end) : IReadOnlyCollection<int>
    {
        public int Count => end - start;
        public IEnumerator<int> GetEnumerator()
        {
            for (var i = start; i < end; i++) yield return rows[i];
        }
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
