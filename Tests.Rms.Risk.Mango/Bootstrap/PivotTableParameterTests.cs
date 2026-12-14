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
using Rms.Risk.Mango.Pivot.Core;
using Rms.Risk.Mango.Pivot.UI.Pivot;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
internal class PivotTableParameterTests
{
    [Test]
    public async Task IncomingDataUpdatesExportAvailabilityWithoutEchoingData()
    {
        var exportChanges = new List<bool>();
        var dataChanges = new List<IPivotedData>();
        var table = new PivotTableComponent();
        var data = new ArrayBasedPivotData(["column"]);
        data.Add(["value"]);
        SetParameters(table, data, false, exportChanges, dataChanges);

        await OnParametersSetAsync(table);
        Assert.That(table.PivotData, Is.SameAs(data));
        Assert.That(table.IsExportEnabled, Is.True);
        Assert.That(exportChanges, Is.EqualTo(new[] { true }));
        Assert.That(dataChanges, Is.Empty);

        SetParameters(table, new ArrayBasedPivotData(["column"]), true, exportChanges, dataChanges);
        await OnParametersSetAsync(table);
        Assert.That(table.IsExportEnabled, Is.False);
        Assert.That(exportChanges, Is.EqualTo(new[] { true, false }));
        Assert.That(dataChanges, Is.Empty);
    }

    /// <summary>Checks that selecting or clearing a pivot does not affect a second table.</summary>
    [Test]
    public void SelectingPivotsKeepsEachTableSelectionIndependent()
    {
        var firstPivot = new GroupedPivot { Text = "First", Pivot = new() { Name = "First" } };
        var secondPivot = new GroupedPivot { Text = "Second", Pivot = new() { Name = "Second" } };
        var collection = new GroupedCollection
        {
            DataSourcePrefix = "source",
            CollectionNameWithoutPrefix = "collection",
            Pivots = [firstPivot, secondPivot]
        };
        var first = new PivotTableComponent();
        var second = new PivotTableComponent();
        SelectPivot(first, collection, "First");
        SelectPivot(second, collection, "Second");
        Assert.That(first.SelectedCollectionNode, Is.SameAs(collection));
        Assert.That(first.SelectedPivotNode, Is.SameAs(firstPivot));
        Assert.That(second.SelectedPivotNode, Is.SameAs(secondPivot));

        SelectPivot(first, collection, "Missing");
        Assert.That(first.SelectedPivotNode, Is.Null);
        Assert.That(second.SelectedPivotNode, Is.SameAs(secondPivot));
        SelectPivot(first, null, "First");
        Assert.That(first.SelectedCollectionNode, Is.Null);
        Assert.That(first.SelectedPivotNode, Is.Not.Null);
    }

    private static void SelectPivot(PivotTableComponent table, GroupedCollection? collection, string name) =>
        typeof(PivotTableComponent).GetMethod("SelectPivot", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(table, [collection, name]);

    private static void SetParameters(PivotTableComponent table, IPivotedData data, bool enabled,
        List<bool> exportChanges, List<IPivotedData> dataChanges) =>
        ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            ["PivotData"] = data,
            ["IsExportEnabled"] = enabled,
            ["IsExportEnabledChanged"] = EventCallback.Factory.Create<bool>(new object(), (bool value) => exportChanges.Add(value)),
            ["PivotDataChanged"] = EventCallback.Factory.Create<IPivotedData>(new object(), (IPivotedData value) => dataChanges.Add(value))
        }).SetParameterProperties(table);

    private static Task OnParametersSetAsync(PivotTableComponent table) =>
        (Task)typeof(PivotTableComponent).GetMethod("OnParametersSetAsync", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(table, null)!;
}
