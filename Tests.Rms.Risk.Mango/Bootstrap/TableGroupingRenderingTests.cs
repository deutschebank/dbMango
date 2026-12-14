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
using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Web.Virtualization;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Moq;
using Rms.Risk.Mango.Pivot.Core;
using Rms.Risk.Mango.Pivot.UI.Controls;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
internal class TableGroupingRenderingTests
{
    [Test]
    public async Task ViewportIsSizedToPageRowsWhetherCollapsedOrExpanded()
    {
        var source = new ArrayBasedPivotData(["Key"]);
        for (var i = 0; i < 200; i++)
            source.Add([$"K{i / 2:D3}"]);
        var grouping = new PivotTableGroupingAdapter(source, new() { KeyFields = ["Key"] });
        await grouping.SetSettingsAsync(new() { Fields = ["Key"] });
        var activator = new CapturingActivator();
        await using var provider = Services(activator);
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<TableControl>(ParameterView.FromDictionary(
                new Dictionary<string, object?> { ["Items"] = source, ["Grouping"] = grouping, ["PageSize"] = 47 }));
            await activator.Table!.SetColumnFilter("Key", []);
            const string pageHeight = "max-height:var(--tc-group-page-height,1568px)";
            Assert.That(root.ToHtmlString(), Does.Contain(pageHeight));
            Assert.That(root.ToHtmlString(), Does.Contain("data-page-rows=\"47\""));
            var provide = typeof(GroupedTableRows).GetMethod("ProvideRows", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var result = await (ValueTask<ItemsProviderResult<GroupedTableRows.PositionedEntry>>)provide.Invoke(
                activator.Rows, [new ItemsProviderRequest(0, 1000, default)])!;
            Assert.That(result.Items.Count(), Is.EqualTo(47));
            Assert.That(result.Items.All(item => item.Entry.IsGroup), Is.True);
            await result.Items.First().View.ToggleAsync(result.Items.First().Entry.Group);
            Assert.That(root.ToHtmlString(), Does.Contain(pageHeight));
            Assert.That(root.ToHtmlString(), Does.Contain("data-page-rows=\"47\""));
        });
    }

    [Test]
    public async Task RootPagesAndPageSizeChangesNeverRetainAnotherPagesGroups()
    {
        var source = new ArrayBasedPivotData(["Key"]);
        for (var i = 0; i < 50; i++)
            source.Add([$"K{i / 2:D2}"]);
        var grouping = new PivotTableGroupingAdapter(source, new() { KeyFields = ["Key"] });
        await grouping.SetSettingsAsync(new() { Fields = ["Key"] });
        var activator = new CapturingActivator();
        await using var provider = Services(activator);
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<TableControl>(ParameterView.FromDictionary(
                new Dictionary<string, object?> { ["Items"] = source, ["Grouping"] = grouping, ["PageSize"] = 10 }));
            var table = activator.Table!;
            await table.SetColumnFilter("Key", []);
            var provide = typeof(GroupedTableRows).GetMethod("ProvideRows", BindingFlags.Instance | BindingFlags.NonPublic)!;
            async Task<string[]> Labels()
            {
                var result = await (ValueTask<ItemsProviderResult<GroupedTableRows.PositionedEntry>>)provide.Invoke(
                    activator.Rows, [new ItemsProviderRequest(0, 1000, default)])!;
                return result.Items.Select(item => item.View.GetLabel(item.Entry.Group)).ToArray();
            }
            Assert.That(await Labels(), Is.EqualTo(Enumerable.Range(0, 10).Select(i => $"K{i:D2}")));
            var firstWindow = activator.VirtualRows;
            await table.NavigateToPage(2);
            Assert.That(activator.VirtualRows, Is.Not.SameAs(firstWindow));
            Assert.That(await Labels(), Is.EqualTo(Enumerable.Range(10, 10).Select(i => $"K{i:D2}")));
            Assert.That(root.ToHtmlString(), Does.Contain("10 of 25 top-level groups"));
            await table.NavigateToPage(3);
            Assert.That(await Labels(), Is.EqualTo(Enumerable.Range(20, 5).Select(i => $"K{i:D2}")));
            Assert.That(root.ToHtmlString(), Does.Contain("5 of 25 top-level groups"));
            await table.SetParametersAsync(ParameterView.FromDictionary(
                new Dictionary<string, object?> { ["PageSize"] = 3 }));
            Assert.That(await Labels(), Has.Length.EqualTo(3));
            await grouping.CollapseAllAsync();
            Assert.That(await Labels(), Has.Length.EqualTo(3));
        });
    }

    [Test]
    public async Task PositioningFailureReportsAnErrorWithoutBreakingTheRenderer()
    {
        var source = new ArrayBasedPivotData(["Key"]);
        source.Add(["A"]); source.Add(["A"]);
        var grouping = new PivotTableGroupingAdapter(source, new() { KeyFields = ["Key"] });
        await grouping.SetSettingsAsync(new() { Fields = ["Key"] });
        var view = await grouping.BuildAsync(null, null, TableControl.SortModeType.NoSort, default);
        var observer = new Mock<IJSObjectReference>();
#pragma warning disable BL0016 // Configuring a mocked interop failure, not issuing a JS call.
        observer.Setup(js => js.InvokeAsync<Microsoft.JSInterop.Infrastructure.IJSVoidResult>(
                "seek", It.IsAny<object?[]>()))
            .ThrowsAsync(new JSException("Unable to position the grouped table row."));
#pragma warning restore BL0016
        var errors = new List<string?>();
        var activator = new CapturingActivator();
        await using var provider = Services(activator);
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync<GroupedTableRows>(ParameterView.FromDictionary(
                new Dictionary<string, object?>
                {
                    ["Items"] = source, ["View"] = view, ["Fields"] = grouping.AvailableFields,
                    ["Settings"] = grouping.Settings, ["FirstRoot"] = 0, ["RootCount"] = 1,
                    ["PositioningErrorChanged"] = EventCallback.Factory.Create<string?>(new object(),
                        message => errors.Add(message))
                }));
            var rows = activator.Rows!;
            var type = typeof(GroupedTableRows);
            Assert.That(type.GetField("_seek", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(rows),
                Is.Null, "Initial rendering must reset scroll instead of seeking a possibly nonexistent row.");
            type.GetField("_observer", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(rows, observer.Object);
            await rows.SeekAsync(new ChangeEventArgs { Value = "1" });
            var afterRender = type.GetMethod("OnAfterRenderAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
            await (Task)afterRender.Invoke(rows, [false])!;
            Assert.That(errors.Last(), Does.Contain("Unable to position"));
            await view.ToggleAsync(0);
            Assert.That(view.IsExpanded(0), Is.True);
            await rows.SeekAsync(new ChangeEventArgs { Value = "1" });
            Assert.That(errors.Last(), Is.Null, "Retrying clears the previous positioning error.");
        });
    }

    [Test]
    public async Task ViewportRefreshPreservesCollapsedHierarchyAndSourceRows()
    {
        var source = new ArrayBasedPivotData(["Key", "Value"]);
        for (var i = 0; i < 200; i++)
            source.Add([$"K{i / 2:D3}", i]);
        var grouping = new PivotTableGroupingAdapter(source, new() { KeyFields = ["Key"], DataFields = ["Value"] });
        await grouping.SetSettingsAsync(new() { Fields = ["Key"] });
        var view = await grouping.BuildAsync(null, null, TableControl.SortModeType.NoSort, default);
        var expected = view.GetWindow(0, 100, 0, 100).ToArray();
        var revision = grouping.Revision;
        var activator = new CapturingActivator();
        await using var provider = Services(activator);
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync<GroupedTableRows>(ParameterView.FromDictionary(
                new Dictionary<string, object?>
                {
                    ["Items"] = source, ["View"] = view, ["Fields"] = grouping.AvailableFields,
                    ["Settings"] = grouping.Settings, ["FirstRoot"] = 0, ["RootCount"] = 100
                }));
            await activator.Rows!.RefreshViewportAsync();
            await activator.Rows.RefreshViewportAsync();
            Assert.That(view.CountVisible(0, 100), Is.EqualTo(100));
            Assert.That(view.GetWindow(0, 100, 0, 100), Is.EqualTo(expected));
            Assert.That(expected.All(entry => entry.IsGroup && !view.IsExpanded(entry.Group)), Is.True);
            await grouping.CollapseAllAsync();
            Assert.That(view.GetWindow(0, 100, 0, 100), Is.EqualTo(expected));
            Assert.That(grouping.Revision, Is.EqualTo(revision));
            Assert.That(source.Count, Is.EqualTo(200));
        });
    }

    [Test]
    public async Task PreviousWindowRowsRetainPositionsWhenProviderAdvancesOrSeeks()
    {
        var source = new ArrayBasedPivotData(["Key", "Value"]);
        for (var i = 0; i < 100; i++)
            source.Add([$"K{i / 2:D2}", i]);
        var grouping = new PivotTableGroupingAdapter(source, new() { KeyFields = ["Key"], DataFields = ["Value"] });
        await grouping.SetSettingsAsync(new() { Fields = ["Key"], InitialExpanded = true });
        var view = await grouping.BuildAsync(null, null, TableControl.SortModeType.NoSort, default);
        var activator = new CapturingActivator();
        await using var provider = Services(activator);
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync<GroupedTableRows>(ParameterView.FromDictionary(
                new Dictionary<string, object?>
                {
                    ["Items"] = source, ["View"] = view, ["Fields"] = grouping.AvailableFields,
                    ["Settings"] = grouping.Settings, ["FirstRoot"] = 0, ["RootCount"] = 50
                }));
            var provide = typeof(GroupedTableRows).GetMethod("ProvideRows", BindingFlags.Instance | BindingFlags.NonPublic)!;
            async Task<GroupedTableRows.PositionedEntry[]> Window(int start) =>
                (await (ValueTask<ItemsProviderResult<GroupedTableRows.PositionedEntry>>)provide.Invoke(
                    activator.Rows, [new ItemsProviderRequest(start, 3, default)])!).Items.ToArray();
            var old = await Window(132);
            Assert.That(old[0].Entry.Group, Is.EqualTo(44));
            Assert.That(old[0].Entry.IsGroup, Is.True);
            await Window(0);
            foreach (var item in old)
            {
                var rendered = await renderer.RenderComponentAsync<FragmentHost>(ParameterView.FromDictionary(
                    new Dictionary<string, object?> { ["ChildContent"] = activator.VirtualRows!.ItemContent!(item) }));
                Assert.That(rendered.ToHtmlString(), Does.Contain($"data-group-position=\"{item.Position}\""));
            }
            await activator.Rows!.SeekAsync(new ChangeEventArgs { Value = "100" });
            await Window(30);
            var header = await renderer.RenderComponentAsync<FragmentHost>(ParameterView.FromDictionary(
                new Dictionary<string, object?> { ["ChildContent"] = activator.VirtualRows!.ItemContent!(old[0]) }));
            Assert.That(header.ToHtmlString(), Does.Contain("data-group-position=\"132\"").And.Contain("K44"));
        });
    }

    [Test]
    public async Task GroupedToolbarAndLockedHeaderFooterDoNotChangeFlatMarkup()
    {
        var source = new ArrayBasedPivotData(["Key", "Value"]);
        source.Add(["A", 1]); source.Add(["A", 2]);
        var grouping = new PivotTableGroupingAdapter(source, new() { KeyFields = ["Key"], DataFields = ["Value"] });
        await grouping.SetSettingsAsync(new() { Fields = ["Key"], InitialExpanded = true });
        var totals = new MinMaxCache();
        totals.Update(source);
        var activator = new CapturingActivator();
        await using var provider = Services(activator);
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            RenderFragment columns = builder =>
            {
                builder.OpenComponent<TableColumnControl>(0);
                builder.AddAttribute(1, "Name", "Value");
                builder.AddAttribute(2, "Field", "Value");
                builder.CloseComponent();
            };
            var root = await renderer.RenderComponentAsync<TableControl>(ParameterView.FromDictionary(
                new Dictionary<string, object?> { ["Items"] = source, ["Grouping"] = grouping,
                    ["Totals"] = totals, ["ChildContent"] = columns }));
            var table = activator.Table!;
            await table.SetColumnFilter("Key", []);
            var html = root.ToHtmlString();
            Assert.That(html, Does.Match(@"<button\b[^>]*>[^<]*<span class=""ui-icon-font icon-caret-down""[^>]*></span>\s*<span class=""p-1"">Expand all</span>\s*</button>"));
            Assert.That(html, Does.Match(@"<button\b[^>]*>[^<]*<span class=""ui-icon-font icon-caret-right""[^>]*></span>\s*<span class=""p-1"">Collapse all</span>\s*</button>"));
            var actions = html.IndexOf("Go to visible row", StringComparison.Ordinal);
            Assert.That(actions, Is.GreaterThan(html.IndexOf("Collapse all", StringComparison.Ordinal)));
            Assert.That(actions, Is.LessThan(html.IndexOf("</details>", StringComparison.Ordinal)));
            Assert.That(html, Does.Contain("<thead style=\"position:sticky;top:0")
                .And.Contain("<tfoot style=\"position:sticky;bottom:0")
                .And.Contain("border-collapse:separate;border-spacing:0"));
            Assert.That(html.IndexOf(">Total</td>", StringComparison.Ordinal),
                Is.GreaterThan(html.IndexOf("<tfoot", StringComparison.Ordinal)));
            await table.SetParametersAsync(ParameterView.FromDictionary(
                new Dictionary<string, object?> { ["Grouping"] = null }));
            await table.SetColumnFilter("Key", []);
            html = root.ToHtmlString();
            Assert.That(html, Does.Not.Contain("position:sticky").And.Not.Contain("Go to visible row")
                .And.Not.Contain("tc-group-viewport").And.Not.Contain("border-collapse:separate")
                .And.Contain("<thead>").And.Contain("<tfoot>"));
            Assert.That(html.IndexOf(">Total", StringComparison.Ordinal),
                Is.LessThan(html.IndexOf("<tfoot", StringComparison.Ordinal)));
        });
    }

    [Test]
    public async Task HeadersPreserveColumnBackgroundWithoutBoldAndPrunedKeysRemainVisibleInDetails()
    {
        var source = new ArrayBasedPivotData(["Book", "Tenor", "Value"]);
        source.Add(["CHFX", "2Y", 1]); source.Add(["CHFX", "1Y", 2]);
        var grouping = new PivotTableGroupingAdapter(source, new() { KeyFields = ["Book", "Tenor"], DataFields = ["Value"] });
        await grouping.SetSettingsAsync(new() { Fields = ["Book", "Tenor"], HideRepeatedKeys = true, InitialExpanded = true });
        var view = await grouping.BuildAsync(null, null, TableControl.SortModeType.NoSort, default);
        var activator = new CapturingActivator();
        await using var provider = Services(activator);
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            TableColumnControl Column(string field)
            {
                var column = new TableColumnControl();
                ParameterView.FromDictionary(new Dictionary<string, object?> { ["Field"] = field, ["Name"] = field })
                    .SetParameterProperties(column);
                return column;
            }
            await renderer.RenderComponentAsync<GroupedTableRows>(ParameterView.FromDictionary(
                new Dictionary<string, object?>
                {
                    ["Items"] = source, ["View"] = view, ["Fields"] = grouping.AvailableFields,
                    ["Settings"] = grouping.Settings, ["FirstRoot"] = 0, ["RootCount"] = 1,
                    ["CellStyle"] = (Func<IPivotedData, int, TableColumnControl, string>)((data, row, _) =>
                    {
                        Assert.That(data, Is.SameAs(source));
                        Assert.That(row, Is.InRange(0, source.Count - 1));
                        return "background-color:#123456";
                    }),
                    ["Columns"] = new[] { Column("Book"), Column("Tenor"), Column("Value") }
                }));
            var provide = typeof(GroupedTableRows).GetMethod("ProvideRows", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var window = await (ValueTask<ItemsProviderResult<GroupedTableRows.PositionedEntry>>)provide.Invoke(activator.Rows,
                [new ItemsProviderRequest(0, 3, default)])!;
            var entries = window.Items.ToArray();
            var header = await renderer.RenderComponentAsync<FragmentHost>(ParameterView.FromDictionary(
                new Dictionary<string, object?> { ["ChildContent"] = activator.VirtualRows!.ItemContent!(entries[0]) }));
            Assert.That(header.ToHtmlString(), Does.Contain(">CHFX</span>").And.Not.Contain("<strong")
                .And.Not.Contain("totals-row").And.Contain("tc-group-row").And.Contain("background-color:#123456")
                .And.Not.Contain("Book: CHFX"));
            Assert.That(header.ToHtmlString(), Does.Contain("icon-caret-down").And.Contain("aria-expanded=\"true\"")
                .And.Contain("aria-label=\"Collapse CHFX\"").And.Not.Contain("[-]"));
            Assert.That(header.ToHtmlString(), Does.Contain("width:20px;height:20px;min-width:20px;padding:0"));
            var groupCells = System.Text.RegularExpressions.Regex.Matches(header.ToHtmlString(), @"<td\b[^>]*>");
            Assert.That(groupCells, Has.Count.EqualTo(4));
            foreach (System.Text.RegularExpressions.Match cell in groupCells)
                Assert.That(cell.Value, Does.Contain("font-weight:normal")
                    .And.Contain("box-shadow:inset 0 0 0 100vmax rgba(255,255,255,0.12)"));
            var detail = await renderer.RenderComponentAsync<FragmentHost>(ParameterView.FromDictionary(
                new Dictionary<string, object?> { ["ChildContent"] = activator.VirtualRows.ItemContent!(entries[1]) }));
            Assert.That(detail.ToHtmlString(), Does.Not.Contain("CHFX").And.Contain("2Y")
                .And.Contain("background-color:#123456").And.Not.Contain("box-shadow:inset"));
            await InvokeGroupClick(activator.VirtualRows.ItemContent!(entries[0]), button: false);
            Assert.That(view.IsExpanded(entries[0].Entry.Group), Is.False);
            await InvokeGroupClick(activator.VirtualRows.ItemContent!(entries[0]), button: true);
            Assert.That(view.IsExpanded(entries[0].Entry.Group), Is.True);
            await InvokeGroupClick(activator.VirtualRows.ItemContent!(entries[0]), button: false);
            var collapsed = await renderer.RenderComponentAsync<FragmentHost>(ParameterView.FromDictionary(
                new Dictionary<string, object?> { ["ChildContent"] = activator.VirtualRows.ItemContent!(entries[0]) }));
            Assert.That(collapsed.ToHtmlString(), Does.Contain("icon-caret-right").And.Contain("aria-expanded=\"false\"")
                .And.Contain("aria-label=\"Expand CHFX\"").And.Not.Contain("[+]"));
        });
    }

    [Test]
    public async Task SingletonPruningUsesFlatRowsAndFilteringCanRestoreGroupedMode()
    {
        var source = new ArrayBasedPivotData(["Key", "Value"]);
        source.Add(["B", 2]); source.Add(["A", 1]); source.Add(["A", 3]);
        var grouping = new PivotTableGroupingAdapter(source, new() { KeyFields = ["Key"], DataFields = ["Value"] });
        await grouping.SetSettingsAsync(new() { Fields = ["Key"], ShowEditor = false });
        var activator = new CapturingActivator();
        await using var provider = Services(activator);
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<TableControl>(ParameterView.FromDictionary(
                new Dictionary<string, object?> { ["Items"] = source, ["Grouping"] = grouping }));
            var table = activator.Table!;
            await table.SetColumnFilter("Key", []);
            Assert.That(root.ToHtmlString(), Does.Contain("tc-group-viewport"));
            await table.SetColumnFilter("Key", ["B"], true);
            Assert.That(root.ToHtmlString(), Does.Not.Contain("tc-group-viewport").And.Contain("Transpose table"));
            Assert.That(table.FilteredRowIndices, Is.EqualTo(new[] { 0 }));
            Assert.That(grouping.Settings.Fields, Is.EqualTo(new[] { "Key" }));
            typeof(TableControl).GetMethod("ToggleTranspose", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(table, null);
            await table.SetColumnFilter("Key", []);
            Assert.That(root.ToHtmlString(), Does.Contain("tc-group-viewport").And.Not.Contain("Transpose table"));
            Assert.That(typeof(TableControl).GetField("_isTransposed", BindingFlags.Instance | BindingFlags.NonPublic)!
                .GetValue(table), Is.False);
        });
    }

    [Test]
    public async Task FlatAndEmptyGroupingKeepSourceTemplatesAndTransposeAndFilterContracts()
    {
        var source = new ArrayBasedPivotData(["Key", "Value"]);
        source.Add(["B", 2]); source.Add(["A", 1]);
        var activator = new CapturingActivator();
        await using var provider = Services(activator);
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var templated = new List<(IPivotedData Source, int Row)>();
            RenderFragment<(int Row, TableColumnControl Column, IPivotedData Data)> template = entry => builder =>
            {
                templated.Add((entry.Data, entry.Row));
                builder.AddContent(0, entry.Data.Get(0, entry.Row));
            };
            RenderFragment columns = builder =>
            {
                builder.OpenComponent<TableColumnControl>(0);
                builder.AddAttribute(1, "Name", "Key");
                builder.AddAttribute(2, "Field", "Key");
                builder.AddAttribute(3, "Template", template);
                builder.CloseComponent();
            };
            var root = await renderer.RenderComponentAsync<TableControl>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Items"] = source, ["ChildContent"] = columns
            }));
            var table = activator.Table!;
            await table.SetColumnFilter("Key", []);
            var flat = root.ToHtmlString();
            Assert.That(flat, Does.Contain("Transpose table"));
            Assert.That(flat, Does.Not.Contain("tc-group-viewport"));
            Assert.That(templated.All(x => ReferenceEquals(x.Source, source)), Is.True);
            Assert.That(templated.Select(x => x.Row), Does.Contain(0).And.Contain(1));
            var grouping = new PivotTableGroupingAdapter(source, new() { KeyFields = ["Key"], DataFields = ["Value"] });
            await grouping.SetSettingsAsync(new() { ShowEditor = false });
            await table.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Grouping"] = grouping }));
            await table.SetColumnFilter("Key", []);
            Assert.That(root.ToHtmlString(), Is.EqualTo(flat));
            await table.SetColumnFilter("Key", ["A"], true);
            Assert.That(table.FilteredRowIndices, Is.EqualTo(new[] { 1 }));
            Assert.That(templated[^1], Is.EqualTo((source, 1)));
        });
    }

    [Test]
    public async Task GroupedRenderingDoesNotInvokeDetailTemplatesForHeadersAndCleansUpSubscriptions()
    {
        var source = new ArrayBasedPivotData(["Key", "Value"]);
        source.Add(["B", 2]); source.Add(["A", 1]);
        source.Add(["B", 3]);
        var grouping = new PivotTableGroupingAdapter(source, new() { KeyFields = ["Key"], DataFields = ["Value"] });
        await grouping.SetSettingsAsync(new() { Fields = ["Key"], ShowEditor = false });
        var activator = new CapturingActivator();
        await using var provider = Services(activator);
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var calls = 0;
            RenderFragment<(int Row, TableColumnControl Column, IPivotedData Data)> template = _ => builder =>
            {
                calls++;
                builder.AddContent(0, "detail");
            };
            RenderFragment columns = builder =>
            {
                builder.OpenComponent<TableColumnControl>(0);
                builder.AddAttribute(1, "Field", "Key");
                builder.AddAttribute(2, "Template", template);
                builder.CloseComponent();
            };
            var root = await renderer.RenderComponentAsync<TableControl>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Items"] = source, ["Grouping"] = grouping, ["ChildContent"] = columns
            }));
            var table = activator.Table!;
            await table.SetColumnFilter("Key", []);
            Assert.That(root.ToHtmlString(), Does.Contain("tc-group-viewport").And.Not.Contain("Transpose table"));
            Assert.That(calls, Is.Zero);
            Assert.That(SubscriberCount(grouping), Is.EqualTo(1));
            var callbacks = 0;
            await table.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["FilteredRowIndicesChanged"] = EventCallback.Factory.Create<List<int>?>(new object(), _ => callbacks++)
            }));
            await grouping.ExpandAllAsync();
            Assert.That(callbacks, Is.Zero);
            await table.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Grouping"] = null }));
            Assert.That(SubscriberCount(grouping), Is.Zero);
            Assert.That(root.ToHtmlString(), Does.Contain("Transpose table"));
            Assert.That(calls, Is.GreaterThan(0));
            await table.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Grouping"] = grouping }));
            ((IDisposable)table).Dispose();
            Assert.That(SubscriberCount(grouping), Is.Zero);
            await grouping.CollapseAllAsync();
        });
    }

    [Test]
    public async Task VirtualCoordinateSegmentsCanSeekLastRowWithoutBrowserSizedSpacers()
    {
        var source = new RepeatedData();
        var grouping = new PivotTableGroupingAdapter(source, new() { KeyFields = ["Key"], DataFields = ["Value"] });
        await grouping.SetSettingsAsync(new() { Fields = ["Key"], InitialExpanded = true });
        var view = await grouping.BuildAsync(null, null, TableControl.SortModeType.NoSort, default);
        var activator = new CapturingActivator();
        await using var provider = Services(activator);
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync<GroupedTableRows>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Items"] = source, ["View"] = view, ["Fields"] = grouping.AvailableFields,
                ["Settings"] = grouping.Settings, ["FirstRoot"] = 0, ["RootCount"] = 1
            }));
            var rows = activator.Rows!;
            var seek = typeof(GroupedTableRows).GetMethod("SeekAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
            await (Task)seek.Invoke(rows, [new ChangeEventArgs { Value = "5000001" }])!;
            var provide = typeof(GroupedTableRows).GetMethod("ProvideRows", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var result = await (ValueTask<ItemsProviderResult<GroupedTableRows.PositionedEntry>>)provide.Invoke(rows,
                [new ItemsProviderRequest(99_998, 20, default)])!;
            Assert.That(result.TotalItemCount, Is.EqualTo(100_000));
            Assert.That(result.Items.Select(x => x.Entry.SourceRow), Is.EqualTo(new[] { 4_999_998, 4_999_999 }));
            Assert.That(await rows.ShiftSegmentAsync(-1), Is.EqualTo(-50_000));
            result = await (ValueTask<ItemsProviderResult<GroupedTableRows.PositionedEntry>>)provide.Invoke(rows,
                [new ItemsProviderRequest(0, 10, default)])!;
            Assert.That(result.Items.Count(), Is.EqualTo(10));
            Assert.That(result.TotalItemCount, Is.EqualTo(100_000));
        });
    }

    [Test]
    [CancelAfter(15_000)]
    public async Task ColumnFilterDoesNotBlockCooperativeGroupingBuild()
    {
        var source = new RepeatedData();
        var grouping = new PivotTableGroupingAdapter(source, new() { KeyFields = ["Key"] });
        await grouping.SetSettingsAsync(new() { Fields = ["Key"], ShowEditor = false });
        var activator = new CapturingActivator();
        await using var provider = Services(activator);
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            RenderFragment columns = b =>
            {
                b.OpenComponent<TableColumnControl>(0);
                b.AddAttribute(1, "Field", "Key");
                b.CloseComponent();
            };
            await renderer.RenderComponentAsync<TableControl>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Items"] = source, ["Grouping"] = grouping, ["ChildContent"] = columns
            }));
            var table = activator.Table!;
            var column = activator.Column!;
            column.SetFilter("K");
            await table.SetColumnFilter("Key", ["K"]);
            Assert.That(table.FilteredRowIndices, Has.Count.EqualTo(source.Count));
            column.SetFilter("Missing");
            await table.SetColumnFilter("Key", ["Missing"]);
            Assert.That(table.FilteredRowIndices, Is.Empty);
        });
    }

    private static int SubscriberCount(PivotTableGroupingAdapter adapter) =>
        ((Delegate?)typeof(PivotTableGroupingAdapter).GetField("Changed", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(adapter))?.GetInvocationList().Length ?? 0;

#pragma warning disable BL0006
    private static async Task InvokeGroupClick(RenderFragment content, bool button)
    {
        using var builder = new RenderTreeBuilder();
        content(builder);
        var frames = builder.GetFrames();
        var attributes = frames.Array.Take(frames.Count)
            .Where(frame => frame.FrameType == Microsoft.AspNetCore.Components.RenderTree.RenderTreeFrameType.Attribute)
            .ToArray();
        Assert.That(attributes.Any(frame => frame.AttributeName == "__internal_stopPropagation_onclick" &&
            Equals(frame.AttributeValue, true)), Is.True, "The caret click must not bubble to the row.");
        var callback = attributes.Single(frame => frame.AttributeName == (button ? "OnClick" : "onclick")).AttributeValue;
        await ((EventCallback)callback).InvokeAsync();
    }
#pragma warning restore BL0006

    private static ServiceProvider Services(CapturingActivator activator) => new ServiceCollection().AddLogging()
        .AddSingleton<IComponentActivator>(activator).AddSingleton(Mock.Of<IJSRuntime>()).BuildServiceProvider();

    private sealed class CapturingActivator : IComponentActivator
    {
        public TableControl? Table { get; private set; }
        public GroupedTableRows? Rows { get; private set; }
        public TableColumnControl? Column { get; private set; }
        public Virtualize<GroupedTableRows.PositionedEntry>? VirtualRows { get; private set; }
        public IComponent CreateInstance(Type componentType)
        {
            var component = (IComponent)Activator.CreateInstance(componentType)!;
            if (component is TableControl table) Table = table;
            if (component is GroupedTableRows rows) Rows = rows;
            if (component is TableColumnControl column) Column = column;
            if (component is Virtualize<GroupedTableRows.PositionedEntry> virtualRows) VirtualRows = virtualRows;
            return component;
        }
    }

    private sealed class FragmentHost : ComponentBase
    {
        [Parameter] public RenderFragment? ChildContent { get; set; }
        protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, ChildContent);
    }

    private sealed class RepeatedData : IPivotedData
    {
        private readonly object _key = "K";
        public string Id => "repeated";
        public int Count => 5_000_000;
        public IReadOnlyCollection<string> Headers { get; } = ["Key", "Value"];
        public object Get(int col, int row) => _key;
        public Type GetColumnType(int col) => typeof(string);
        public IPivotedData Filter(Func<int, bool> filter) => throw new AssertionException("No copies.");
    }
}
