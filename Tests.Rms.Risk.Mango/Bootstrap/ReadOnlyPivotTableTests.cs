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
internal class ReadOnlyPivotTableTests
{
    [Test]
    public async Task ExportAvailabilityFollowsDataAndNotifiesChanges()
    {
        var updates = new List<bool>();
        var callback = EventCallback.Factory.Create<bool>(new object(), (bool value) => updates.Add(value));
        var table = new ReadOnlyPivotTable();
        var data = new ArrayBasedPivotData(["column"]);
        data.Add(["value"]);
        SetParameters(table, data, false, callback);
        Assert.That(updates, Is.Empty);

        await OnParametersSetAsync(table);
        Assert.That(table.IsExportEnabled, Is.True);
        Assert.That(updates, Is.EqualTo(new[] { true }));

        SetParameters(table, new ArrayBasedPivotData(["column"]), true, callback);
        await OnParametersSetAsync(table);
        Assert.That(table.IsExportEnabled, Is.False);
        Assert.That(updates, Is.EqualTo(new[] { true, false }));
        await OnParametersSetAsync(table);
        Assert.That(updates, Has.Count.EqualTo(2));
    }

    private static void SetParameters(ReadOnlyPivotTable table, ArrayBasedPivotData data, bool enabled, EventCallback<bool> callback) =>
        ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            ["PivotData"] = data,
            ["IsExportEnabled"] = enabled,
            ["IsExportEnabledChanged"] = callback
        }).SetParameterProperties(table);

    private static Task OnParametersSetAsync(ReadOnlyPivotTable table) =>
        (Task)typeof(ReadOnlyPivotTable).GetMethod("OnParametersSetAsync", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(table, null)!;
}
