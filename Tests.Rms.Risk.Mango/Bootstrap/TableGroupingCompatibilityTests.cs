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
using Rms.Risk.Mango.Pivot.UI.Controls;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
internal class TableGroupingCompatibilityTests
{
    [Test]
    public void ExistingSourceAndTemplateContractsRemainUnchanged()
    {
        Assert.That(typeof(TableControl).GetProperty("Items")!.PropertyType, Is.EqualTo(typeof(IPivotedData)));
        Assert.That(typeof(TableControl).GetProperty("FilteredRowIndices")!.PropertyType, Is.EqualTo(typeof(List<int>)));
        Assert.That(typeof(TableControl).GetProperty("SelectionChanged")!.PropertyType,
            Is.EqualTo(typeof(EventCallback<(int, string)>)));
        Assert.That(typeof(TableColumnControl).GetProperty("Template")!.PropertyType,
            Is.EqualTo(typeof(RenderFragment<(int, TableColumnControl, IPivotedData)>)));
        Assert.That(typeof(TableControl).GetMethod("Source")!.IsGenericMethod, Is.True);
    }

    [Test]
    public void FlatSortingAndFormattingRetainExistingSemantics()
    {
        var comparer = new TableControl.GridComparer(row => new object?[] { null, 2, -3d }[row]);
        var rows = new[] { 0, 1, 2 };
        Array.Sort(rows, comparer);
        Assert.That(rows, Is.EqualTo(new[] { 0, 2, 1 }));
        Assert.That(TableControl.ConvertToString("one\r\ntwo", null), Is.EqualTo("one two"));
    }

    [Test]
    public void GroupingAddsOnlyOneComponentParameter()
    {
        var additions = typeof(TableControl).GetProperties()
            .Where(p => p.Name.Contains("Group", StringComparison.Ordinal) &&
                        p.GetCustomAttribute<ParameterAttribute>() != null).ToArray();
        Assert.That(additions.Select(p => p.Name), Is.EqualTo(new[] { "Grouping" }));
        Assert.That(additions[0].PropertyType, Is.EqualTo(typeof(ITableGroupingAdapter)));
        Assert.That(typeof(TableControl).GetMethod("ExpandAllAsync"), Is.Null);
        Assert.That(typeof(TableControl).GetMethod("CollapseAllAsync"), Is.Null);
    }
}
