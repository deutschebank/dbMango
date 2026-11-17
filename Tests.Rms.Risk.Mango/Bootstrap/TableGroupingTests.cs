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
using System.Diagnostics;
using System.Collections;
using System.Reflection;
using Rms.Risk.Mango.Pivot.Core;
using Rms.Risk.Mango.Pivot.UI.Controls;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
internal class TableGroupingTests
{
    [TestCase(TableControl.SortModeType.Ascending, new[] { "A", "B", "D", "C" })]
    [TestCase(TableControl.SortModeType.Descending, new[] { "C", "B", "D", "A" })]
    [TestCase(TableControl.SortModeType.AscendingAbsolute, new[] { "D", "B", "C", "A" })]
    [TestCase(TableControl.SortModeType.DescendingAbsolute, new[] { "A", "B", "C", "D" })]
    public async Task GroupsSortBySignedSumAndKeepMissingSumInPlace(TableControl.SortModeType mode, string[] expected)
    {
        var source = new ArrayBasedPivotData(["Key", "Value"]);
        source.Add(["A", -9]); source.Add(["A", -1]);
        source.Add(["B", null]); source.Add(["B", null]);
        source.Add(["C", 4]); source.Add(["C", 3]);
        source.Add(["D", 1]); source.Add(["D", 1]);
        var adapter = new PivotTableGroupingAdapter(source, new() { KeyFields = ["Key"], DataFields = ["Value"] });
        await adapter.SetSettingsAsync(new() { Fields = ["Key"], InitialExpanded = true });
        var view = await adapter.BuildAsync(null, "Value", mode, default);
        Assert.That(view.GetWindow(0, 4, 0, 100).Where(e => e.IsGroup).Select(e => view.GetLabel(e.Group)),
            Is.EqualTo(expected));
        view = await adapter.BuildAsync(null, "Key", mode, default);
        Assert.That(view.GetWindow(0, 4, 0, 100).Where(e => e.IsGroup).Select(e => view.GetLabel(e.Group)),
            Is.EqualTo(new[] { "A", "B", "C", "D" }));
    }

    [Test]
    public async Task CustomQuerySummariesIncludeSampledNumericOutputOutsideDataFields()
    {
        var source = new ArrayBasedPivotData(["Ccy", "Declared", "CurveMove", "Count", "Text", "Decimal", "Mixed"]);
        source.Add(["CHF", 1, null, 2L, "42", 1m, 1]);
        source.Add(["CHF", 3, 1.5d, 4L, "7", 2m, "text"]);
        source.Add(["CHF", 5, -0.5d, 6L, "8", 3m, null]);
        var adapter = new PivotTableGroupingAdapter(source, new()
        {
            PivotType = PivotTypeEnum.CustomQuery, KeyFields = ["Ccy"], DataFields = ["Declared"]
        });
        await adapter.SetSettingsAsync(new() { Fields = ["Ccy"] });
        var view = await adapter.BuildAsync(null, null, TableControl.SortModeType.NoSort, default);
        var totals = view.GetTotals(0);
        Assert.That(totals.TryGet("Declared")!.Total, Is.EqualTo(9));
        Assert.That(totals.TryGet("CurveMove")!.Total, Is.EqualTo(1));
        Assert.That(totals.TryGet("Count")!.Total, Is.EqualTo(12));
        foreach (var column in new[] { "Ccy", "Text", "Decimal", "Mixed" })
            Assert.That(totals.TryGet(column), Is.Null, column);
        var filtered = await adapter.BuildAsync(new[] { 0, 1 }, null, TableControl.SortModeType.NoSort, default);
        Assert.That(filtered.GetTotals(0).TryGet("Count")!.Total, Is.EqualTo(6));
    }

    [Test]
    public async Task TrailingSingletonLevelsArePrunedGloballyWithoutChangingSelectedFields()
    {
        var source = new ArrayBasedPivotData(["Book", "Ccy", "Curve", "Amount"]);
        source.Add(["B", "USD", "two", 2]);
        source.Add(["B", "USD", "one", 9]);
        source.Add(["A", "EUR", "only", 5]);
        var adapter = new PivotTableGroupingAdapter(source,
            new() { KeyFields = ["Book", "Ccy", "Curve"], DataFields = ["Amount"] });
        await adapter.SetSettingsAsync(new() { Fields = ["Book", "Ccy", "Curve"], InitialExpanded = true });
        var view = await adapter.BuildAsync(null, "Amount", TableControl.SortModeType.Descending, default);
        Assert.That(view.GroupedColumns, Is.EqualTo(new[] { 0, 1 }));
        Assert.That(adapter.Settings.Fields, Is.EqualTo(new[] { "Book", "Ccy", "Curve" }));
        var entries = view.GetWindow(0, view.RootCount, 0, 100);
        Assert.That(entries.Where(e => e.IsGroup).Select(e => e.Depth), Is.EqualTo(new[] { 0, 1, 0, 1 }));
        Assert.That(entries.Where(e => !e.IsGroup).Select(e => e.SourceRow), Is.EqualTo(new[] { 1, 0, 2 }));
        Assert.That(view.GetLabel(entries[0].Group), Is.EqualTo("B"));
        Assert.That(view.GetContext(entries[1].Group), Is.EqualTo("Book: B / Ccy: USD"));
        Assert.That(view.GetTotals(entries[0].Group).TryGet("Amount")!.Total, Is.EqualTo(11));
        source.Add(["B", "USD", "one", 3]);
        adapter.Bind(source);
        view = await adapter.BuildAsync(null, null, TableControl.SortModeType.NoSort, default);
        Assert.That(view.GroupedColumns, Has.Count.EqualTo(3), "One non-singleton leaf preserves the whole level.");
        view = await adapter.BuildAsync(new[] { 0, 2 }, null, TableControl.SortModeType.NoSort, default);
        Assert.That(view.GroupedColumns, Is.Empty, "Prune repeatedly through the root when every remaining group is singleton.");
        view = await adapter.BuildAsync(null, null, TableControl.SortModeType.NoSort, default);
        Assert.That(view.GroupedColumns, Has.Count.EqualTo(3), "Filtering must not modify the saved selection.");
    }

    [TestCase("Ccy", "Curve")]
    [TestCase("_id.Ccy", "_id.Curve")]
    public async Task CustomQueryProjectedKeysOutsideQueryKeyFieldsResolveAndAppearInEditor(string ccy, string curve)
    {
        var source = new ArrayBasedPivotData(["Ccy", "Curve", "FundingName", "Tenor", "Book", "RhoMove"]);
        source.Add(["CHF", "SARON", "F1", "1Y", "B", 2]);
        source.Add(["CHF", "SARON", "F2", "2Y", "B", 3]);
        source.Add(["USD", "SOFR", "F1", "1Y", "B", 4]);
        source.UpdateHeaders(h => h == "Ccy" ? "Currency" : h);
        source.ReorderColumns(["RhoMove", "Curve", "Currency", "Book", "Tenor", "FundingName"]);
        var adapter = new PivotTableGroupingAdapter(source, new()
        {
            PivotType = PivotTypeEnum.CustomQuery, KeyFields = ["Book"], DataFields = ["RhoMove"]
        });
        Assert.That(adapter.AvailableFields.Select(f => f.Id),
            Is.EquivalentTo(new[] { "Book", "Ccy", "Curve", "FundingName", "Tenor" }));
        await adapter.SetSettingsAsync(new() { Fields = [ccy, curve], InitialExpanded = true });
        Assert.That(adapter.Settings.Fields, Is.EqualTo(new[] { "Ccy", "Curve" }));
        var view = await adapter.BuildAsync(null, null, TableControl.SortModeType.NoSort, default);
        Assert.That(view.GroupedColumns, Is.EqualTo(new[] { 2, 1 }));
        Assert.That(view.GetLabel(0), Is.EqualTo("CHF"));
        Assert.That(view.GetTotals(0).TryGet("RhoMove")!.Total, Is.EqualTo(5));
        Assert.That(view.GetWindow(0, 1, 0, 20).Where(e => !e.IsGroup).Select(e => e.SourceRow),
            Is.EqualTo(new[] { 0, 1 }));
        _ = await Assert.ThrowsAsync<ArgumentException>(() =>
            adapter.SetSettingsAsync(new() { Fields = ["Ccy", "_id.Ccy"] }));
    }

    private static ArrayBasedPivotData Data()
    {
        var data = new ArrayBasedPivotData(["Region", "Desk", "Amount", "Decimal"]);
        data.Add(["B", "x", 4, 1m]);
        data.Add(["A", "y", -2, 2m]);
        data.Add(["A", "x", 3, 3m]);
        data.Add(["A", "x", 1, 4m]);
        data.Add(["B", "z", 8, 5m]);
        return data;
    }

    private static PivotDefinition Definition() => new()
    {
        KeyFields = ["Region", "Desk"], DataFields = ["Amount", "Decimal"]
    };

    [Test]
    public async Task NestedGroupsKeepOriginalIndicesAndTotalsAndPageByRoots()
    {
        var source = Data();
        var adapter = new PivotTableGroupingAdapter(source, Definition());
        await adapter.SetSettingsAsync(new() { Fields = ["Region", "Desk"], InitialExpanded = true });
        var view = await adapter.BuildAsync(null, "Amount", TableControl.SortModeType.Descending, default);
        Assert.That(view.RootCount, Is.EqualTo(2));
        var page = view.GetWindow(0, 1, 0, 100);
        Assert.That(page.Where(x => !x.IsGroup).Select(x => x.SourceRow), Is.EqualTo(new[] { 4, 0 }));
        Assert.That(view.GetLabel(page[0].Group), Is.EqualTo("B"));
        Assert.That(view.GetTotals(page[0].Group).TryGet("Amount")!.Total, Is.EqualTo(12));
        Assert.That(view.GetTotals(page[0].Group).TryGet("Region"), Is.Null);
        Assert.That(view.GetTotals(page[0].Group).TryGet("Decimal"), Is.Null);
        var second = view.GetWindow(1, 1, 0, 100);
        Assert.That(second.Where(x => !x.IsGroup).Select(x => x.SourceRow), Is.EqualTo(new[] { 2, 3, 1 }));
        Assert.That(view.CountVisible(0, 1), Is.EqualTo(page.Count));
        Assert.That(view.CountVisible(1, 1), Is.EqualTo(second.Count));
        for (var start = 0; start < page.Count; start++)
            Assert.That(view.GetWindow(0, 1, start, 2), Is.EqualTo(page.Skip(start).Take(2)));
        Assert.That(source.Count, Is.EqualTo(5));
        Assert.That(source.Get(0, 0), Is.EqualTo("B"));
    }

    [Test]
    public async Task ExpansionIsAwaitedAndDoesNotReadCellsOrRebuild()
    {
        var source = new GeneratedData(1000, singleRoot: true);
        var adapter = new PivotTableGroupingAdapter(source, new() { KeyFields = ["C0"], DataFields = ["C1"] });
        await adapter.SetSettingsAsync(new() { Fields = ["C0"] });
        var view = await adapter.BuildAsync(null, null, TableControl.SortModeType.NoSort, default);
        var reads = source.Reads;
        var notifications = new List<TableGroupExpansion>();
        adapter.ExpansionChanged = value => { notifications.Add(value); return Task.CompletedTask; };
        var revision = adapter.Revision;
        await adapter.ExpandAllAsync();
        Assert.That(view.CountVisible(0, 1), Is.EqualTo(1001));
        Assert.That(view.GetWindow(0, 1, 999, 2).Select(x => x.SourceRow), Is.EqualTo(new[] { 998, 999 }));
        await adapter.CollapseAllAsync();
        Assert.That(view.CountVisible(0, 1), Is.EqualTo(1));
        Assert.That(source.Reads, Is.EqualTo(reads));
        Assert.That(adapter.Revision, Is.EqualTo(revision));
        Assert.That(notifications, Is.EqualTo(new[] { new TableGroupExpansion(null, true), new TableGroupExpansion(null, false) }));
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        adapter.ExpansionChanged = _ => completion.Task;
        var expansion = view.ToggleAsync(0);
        Assert.That(expansion.IsCompleted, Is.False);
        completion.SetResult();
        await expansion;
    }

    [Test]
    public async Task FilteringEmptyResultsAndStableExpansionPaths()
    {
        var adapter = new PivotTableGroupingAdapter(Data(), Definition());
        await adapter.SetSettingsAsync(new() { Fields = ["Region", "Desk"] });
        var view = await adapter.BuildAsync(null, null, TableControl.SortModeType.NoSort, default);
        var root = view.GetWindow(0, 1, 0, 1)[0].Group;
        await view.ToggleAsync(root);
        var filtered = await adapter.BuildAsync(new[] { 2, 3 }, null, TableControl.SortModeType.NoSort, default);
        Assert.That(filtered.RootCount, Is.EqualTo(1));
        Assert.That(filtered.IsExpanded(0), Is.True);
        Assert.That(filtered.GetTotals(0).TryGet("Amount")!.Total, Is.EqualTo(4));
        var empty = await adapter.BuildAsync(Array.Empty<int>(), null, TableControl.SortModeType.NoSort, default);
        Assert.That(empty.RootCount, Is.Zero);
        Assert.That(empty.GetWindow(0, 10, 0, 100), Is.Empty);
    }

    [Test]
    public async Task KeyWithoutSumDoesNotReorderGroupsOrMergeTypedKeys()
    {
        var data = Data();
        var adapter = new PivotTableGroupingAdapter(data, Definition());
        await adapter.SetSettingsAsync(new() { Fields = ["Region", "Desk"], InitialExpanded = true });
        var view = await adapter.BuildAsync(null, "Desk", TableControl.SortModeType.Descending, default);
        Assert.That(view.GetWindow(0, 1, 0, 100).Where(x => !x.IsGroup).Select(x => x.SourceRow),
            Is.EqualTo(new[] { 2, 3, 1 }));
        var typed = new ArrayBasedPivotData(["K"]);
        typed.Add([1]); typed.Add([1d]); typed.Add([null]); typed.Add(["1"]);
        typed.Add([1]); typed.Add([1d]); typed.Add([null]); typed.Add(["1"]);
        adapter.Bind(typed, new() { KeyFields = ["K"] });
        await adapter.SetSettingsAsync(new() { Fields = ["K"] });
        view = await adapter.BuildAsync(null, null, TableControl.SortModeType.NoSort, default);
        Assert.That(view.RootCount, Is.EqualTo(4));
    }

    [Test]
    public async Task RenamedColumnsResolveOriginalIdsAndInvalidFieldsFailExplicitly()
    {
        var data = Data();
        data.UpdateHeaders(name => name == "Region" ? "Location" : name);
        var adapter = new PivotTableGroupingAdapter(data, Definition());
        Assert.That(adapter.AvailableFields[0], Is.EqualTo(new TableGroupingField("Region", "Location", 0)));
        await adapter.SetSettingsAsync(new() { Fields = ["Region"] });
        var view = await adapter.BuildAsync(null, null, TableControl.SortModeType.NoSort, default);
        Assert.That(view.GetLabel(0), Is.EqualTo("A"));
        await adapter.SetSettingsAsync(new() { Fields = ["Missing"] });
        await Assert.ThrowsAsync<ArgumentException>(() => adapter.BuildAsync(null, null, TableControl.SortModeType.NoSort, default));
        await Assert.ThrowsAsync<ArgumentException>(() => adapter.SetSettingsAsync(new() { Fields = ["Region", "Region"] }));
        await adapter.SetSettingsAsync(new() { Fields = ["Region"] });
        adapter.Bind(data, new() { KeyFields = ["Region"], DataFields = ["TransformedAmount"] });
        await Assert.ThrowsAsync<ArgumentException>(() => adapter.BuildAsync(null, null, TableControl.SortModeType.NoSort, default));
    }

    [Test]
    public async Task CancellationAndInvalidationRejectObsoleteBuilds()
    {
        var source = new GeneratedData(100_000, true);
        var adapter = new PivotTableGroupingAdapter(source, new() { KeyFields = ["C0"] });
        await adapter.SetSettingsAsync(new() { Fields = ["C0"] });
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            adapter.BuildAsync(null, null, TableControl.SortModeType.NoSort, cancellation.Token));
        var revision = adapter.Revision;
        var obsolete = adapter.BuildAsync(null, null, TableControl.SortModeType.NoSort, default);
        await adapter.InvalidateAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(() => obsolete);
        Assert.That(adapter.Revision, Is.GreaterThan(revision));
    }

    [TestCase(TableControl.SortModeType.NoSort, new[] { 0, 1, 2 })]
    [TestCase(TableControl.SortModeType.Ascending, new[] { 1, 2, 0 })]
    [TestCase(TableControl.SortModeType.Descending, new[] { 0, 2, 1 })]
    [TestCase(TableControl.SortModeType.AscendingAbsolute, new[] { 2, 1, 0 })]
    [TestCase(TableControl.SortModeType.DescendingAbsolute, new[] { 0, 1, 2 })]
    public async Task AllExistingSortModesStayInsideLeafGroups(TableControl.SortModeType mode, int[] expected)
    {
        var source = new ArrayBasedPivotData(["K", "V"]);
        source.Add(["A", 5]); source.Add(["A", -3]); source.Add(["A", 2]); source.Add(["B", 100]);
        var adapter = new PivotTableGroupingAdapter(source, new() { KeyFields = ["K"], DataFields = ["V"] });
        await adapter.SetSettingsAsync(new() { Fields = ["K"], InitialExpanded = true });
        var view = await adapter.BuildAsync(null, "V", mode, default);
        var root = mode is TableControl.SortModeType.Descending or TableControl.SortModeType.DescendingAbsolute ? 1 : 0;
        Assert.That(view.GetWindow(root, 1, 0, 20).Where(x => !x.IsGroup).Select(x => x.SourceRow), Is.EqualTo(expected));
    }

    [Test]
    public async Task GroupSummariesMatchExistingMinMaxCacheExactly()
    {
        var source = new ArrayBasedPivotData(["Key", "Value"]);
        object?[] values = [1, -3d, 8L, 2u, 5ul, 4m, 9f, null, double.NaN];
        foreach (var value in values) source.Add([1, value]);
        var adapter = new PivotTableGroupingAdapter(source, new() { KeyFields = ["Key"], DataFields = ["Value"] });
        await adapter.SetSettingsAsync(new() { Fields = ["Key"] });
        var view = await adapter.BuildAsync(null, null, TableControl.SortModeType.NoSort, default);
        var type = typeof(IMinMaxCache).Assembly.GetType("Rms.Risk.Mango.Pivot.UI.Controls.MinMaxCache")!;
        var baseline = (IMinMaxCache)Activator.CreateInstance(type, nonPublic: true)!;
        type.GetMethod("Update", [typeof(IPivotedData), typeof(IReadOnlyCollection<int>)])!
            .Invoke(baseline, [source, Enumerable.Range(0, values.Length).ToArray()]);
        var actual = view.GetTotals(0).TryGet("Value")!;
        var expected = baseline.TryGet("Value")!;
        Assert.Multiple(() =>
        {
            Assert.That(actual.Total, Is.EqualTo(expected.Total));
            Assert.That(actual.AbsTotal, Is.EqualTo(expected.AbsTotal));
            Assert.That(actual.MinValue, Is.EqualTo(expected.MinValue));
            Assert.That(actual.MaxValue, Is.EqualTo(expected.MaxValue));
            Assert.That(view.GetTotals(0).TryGet("Key"), Is.Null);
        });
    }

    [Test]
    public async Task ReorderingKeysAndSourceCountChangesInvalidateWithoutMutatingData()
    {
        var source = Data();
        var adapter = new PivotTableGroupingAdapter(source, Definition());
        await adapter.SetSettingsAsync(new() { Fields = ["Desk", "Region"], InitialExpanded = true });
        var view = await adapter.BuildAsync(null, null, TableControl.SortModeType.NoSort, default);
        Assert.That(view.RootCount, Is.EqualTo(3));
        var revision = adapter.Revision;
        source.Add(["C", "w", 10]);
        adapter.Bind(source);
        Assert.That(adapter.Revision, Is.GreaterThan(revision));
        view = await adapter.BuildAsync(null, null, TableControl.SortModeType.NoSort, default);
        Assert.That(view.RootCount, Is.EqualTo(4));
        Assert.That(view.GetWindow(0, 4, 0, 100).Where(x => !x.IsGroup).Select(x => x.SourceRow),
            Is.EquivalentTo(Enumerable.Range(0, 6)));
        await adapter.SetSettingsAsync(new() { Fields = [] });
        Assert.That(adapter.Settings.Fields, Is.Empty);
    }

    [Test]
    public async Task HighCardinalityGroupsHaveBoundedSummaryCacheAndLateWindowDiscovery()
    {
        const int count = 1_000_000;
        var source = new UniqueKeyData(count);
        var adapter = new PivotTableGroupingAdapter(source, new() { KeyFields = ["K"], DataFields = ["V"] });
        await adapter.SetSettingsAsync(new() { Fields = ["K"], InitialExpanded = true });
        var before = GC.GetTotalAllocatedBytes(true);
        var timer = Stopwatch.StartNew();
        var view = await adapter.BuildAsync(null, null, TableControl.SortModeType.NoSort, default);
        timer.Stop();
        var allocated = GC.GetTotalAllocatedBytes(true) - before;
        Assert.That(view.RootCount, Is.EqualTo(count / 2));
        var reads = source.Reads;
        Assert.That(view.GetWindow(count / 2 - 10, 10, 0, 20), Has.Count.EqualTo(20));
        Assert.That(source.Reads, Is.EqualTo(reads));
        Assert.That(allocated, Is.LessThan(count * 120L));
        for (var i = 0; i < 100; i++) view.GetTotals(i);
        var cache = (IDictionary)view.GetType().GetField("_summaries", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
        Assert.That(cache.Count, Is.EqualTo(64));
        TestContext.WriteLine($"500,000 roots (two rows each): build {timer.ElapsedMilliseconds}ms; allocated {allocated:N0} bytes");
    }

    [TestCase(1_000_000)]
    [TestCase(5_000_000)]
    public async Task MillionRowWindowingIsBoundedAndNeverCopiesCells(int count)
    {
        var source = new GeneratedData(count, true);
        var adapter = new PivotTableGroupingAdapter(source, new() { KeyFields = ["C0"], DataFields = ["C1"] });
        await adapter.SetSettingsAsync(new() { Fields = ["C0"], InitialExpanded = true });
        var before = GC.GetTotalAllocatedBytes(true);
        var timer = Stopwatch.StartNew();
        var view = await adapter.BuildAsync(null, null, TableControl.SortModeType.NoSort, default);
        timer.Stop();
        var allocated = GC.GetTotalAllocatedBytes(true) - before;
        var reads = source.Reads;
        var window = view.GetWindow(0, 1, count - 30, 30);
        Assert.That(window, Has.Count.EqualTo(30));
        Assert.That(window[^1].SourceRow, Is.EqualTo(count - 2));
        Assert.That(source.Reads, Is.EqualTo(reads), "Window discovery must not read underlying cells.");
        Assert.That(allocated, Is.LessThan(count * 12L + 5_000_000), "Only compact index/sort buffers should scale with N.");
        TestContext.WriteLine($"{count:N0} rows x 24 columns: build {timer.ElapsedMilliseconds}ms; allocated {allocated:N0} bytes; reads {reads:N0}");
    }

    private sealed class GeneratedData(int count, bool singleRoot) : IPivotedData
    {
        private readonly object _zero = 0;
        public long Reads { get; private set; }
        public string Id => "generated";
        public IReadOnlyCollection<string> Headers { get; } = Enumerable.Range(0, 24).Select(i => $"C{i}").ToArray();
        public int Count => count;
        public object? Get(int col, int row)
        {
            Reads++;
            return col == 0 && singleRoot ? _zero : row;
        }
        public Type GetColumnType(int col) => typeof(int);
        public IPivotedData Filter(Func<int, bool> filter) => throw new AssertionException("Grouping must never copy/filter source data.");
    }

    private sealed class UniqueKeyData(int count) : IPivotedData
    {
        private readonly object[] _keys = Enumerable.Range(0, count).Select(i => (object)i).ToArray();
        public long Reads { get; private set; }
        public string Id => "unique";
        public int Count => count;
        public IReadOnlyCollection<string> Headers { get; } = new[] { "K", "V" }
            .Concat(Enumerable.Range(2, 22).Select(i => $"C{i}")).ToArray();
        public object Get(int col, int row) { Reads++; return _keys[row / 2]; }
        public Type GetColumnType(int col) => typeof(int);
        public IPivotedData Filter(Func<int, bool> filter) => throw new AssertionException("No copying allowed.");
    }
}
