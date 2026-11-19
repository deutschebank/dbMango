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
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Rms.Risk.Mango.Pivot.Core;
using Rms.Risk.Mango.Pivot.UI.Controls;
using Rms.Risk.Mango.Pivot.UI.Pivot;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
internal class PivotDefinitionGroupingTests
{
    [TestCase(typeof(PivotTableComponent), "CurrentPivot")]
    [TestCase(typeof(ReadOnlyPivotTable), "PivotDef")]
    public async Task UndescribedCustomQueryColumnsUseNumericSamplesAndRespectDescriptors(Type type, string definitionParameter)
    {
        var data = new ArrayBasedPivotData(["Ccy", "Number", "Text", "Null"]);
        data.Add(["CHF", 2d, "2", null]); data.Add(["CHF", 3d, "3", null]);
        var component = (ComponentBase)Activator.CreateInstance(type)!;
        ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            ["PivotData"] = data,
            [definitionParameter] = new PivotDefinition { PivotType = PivotTypeEnum.CustomQuery, KeyFields = ["Ccy"] }
        }).SetParameterProperties(component);
        await (Task)type.GetMethod("OnParametersSetAsync", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(component, null)!;
        var should = type.GetMethod("ShouldShowTotals", BindingFlags.Instance | BindingFlags.NonPublic)!;
        Assert.That(should.Invoke(component, ["Number"]), Is.True);
        foreach (var column in new[] { "Ccy", "Text", "Null" })
            Assert.That(should.Invoke(component, [column]), Is.False);
        var replacement = new ArrayBasedPivotData(["Number"]);
        replacement.Add(["not numeric"]);
        ParameterView.FromDictionary(new Dictionary<string, object?> { ["PivotData"] = replacement })
            .SetParameterProperties(component);
        await (Task)type.GetMethod("OnParametersSetAsync", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(component, null)!;
        Assert.That(should.Invoke(component, ["Number"]), Is.False, "New data must invalidate inferred totals.");

        var explicitComponent = (ComponentBase)Activator.CreateInstance(type)!;
        ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            ["PivotData"] = data,
            [definitionParameter] = new PivotDefinition { PivotType = PivotTypeEnum.CustomQuery },
            ["GetColumnDescriptor"] = (Func<string, PivotColumnDescriptor?>)(_ => new() { ShowTotals = false })
        }).SetParameterProperties(explicitComponent);
        await (Task)type.GetMethod("OnParametersSetAsync", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(explicitComponent, null)!;
        Assert.That(should.Invoke(explicitComponent, ["Number"]), Is.False);
    }

    private static ArrayBasedPivotData Data()
    {
        var data = new ArrayBasedPivotData(["Region", "Desk", "Number", "Date", "Flag", "Amount"]);
        data.Add(["East", "A", 12, DateTime.UtcNow, true, 10]);
        data.Add(["West", "B", 24, DateTime.UtcNow, false, 20]);
        return data;
    }

    private static PivotDefinition Definition() => new()
    {
        EnableGrouping = true,
        KeyFields = ["Region", "Number", "Date", "Flag", "Desk"],
        DataFields = ["Amount"]
    };

    [Test]
    public async Task EmptyListUsesOnlyStringKeysInKeyOrderAndDisabledIsOptOut()
    {
        var state = new PivotDefinitionGrouping();
        var data = Data();
        var definition = Definition();
        var adapter = (await state.BindAsync(data, definition, null))!;
        Assert.That(adapter.Settings.Fields, Is.EqualTo(new[] { "Region", "Desk" }));
        var view = await adapter.BuildAsync(null, null, TableControl.SortModeType.NoSort, default);
        Assert.That(view.GroupedColumns, Is.Empty);
        definition.EnableGrouping = false;
        Assert.That(await state.BindAsync(data, definition, null), Is.Null);
        Assert.That(await state.BindAsync(data, null, null), Is.Null);
    }

    [Test]
    public async Task ExplicitKeysKeepOrderAndAllowNonStringKeysAndUpdateInPlace()
    {
        var state = new PivotDefinitionGrouping();
        var definition = Definition();
        definition.GroupingFields = ["Number", "Desk"];
        var data = Data();
        var adapter = (await state.BindAsync(data, definition, null))!;
        Assert.That(adapter.Settings.Fields, Is.EqualTo(new[] { "Number", "Desk" }));
        var revision = adapter.Revision;
        Assert.That(await state.BindAsync(data, definition, null), Is.SameAs(adapter));
        Assert.That(adapter.Revision, Is.EqualTo(revision));
        definition.GroupingFields.Reverse();
        await state.BindAsync(data, definition, null);
        Assert.That(adapter.Settings.Fields, Is.EqualTo(new[] { "Desk", "Number" }));
        definition.GroupingFields.Clear();
        await state.BindAsync(data, definition, null);
        Assert.That(adapter.Settings.Fields, Is.EqualTo(new[] { "Region", "Desk" }));
    }

    [Test]
    public async Task NoStringKeysStaysFlatAndUnknownExplicitKeysFail()
    {
        var state = new PivotDefinitionGrouping();
        var definition = Definition();
        definition.KeyFields = ["Number", "Date", "Flag"];
        var adapter = (await state.BindAsync(Data(), definition, null))!;
        Assert.That(adapter.Settings.Fields, Is.Empty);
        definition.GroupingFields = ["Missing"];
        adapter = (await state.BindAsync(Data(), definition, null))!;
        _ = Assert.ThrowsAsync<ArgumentException>(() =>
            adapter.BuildAsync(null, null, TableControl.SortModeType.NoSort, default));
    }

    [Test]
    public async Task AutomaticFieldsUseOriginalNamesAfterRenamingAndReordering()
    {
        var data = Data();
        data.UpdateHeaders(header => header == "Region" ? "Area" : header);
        data.ReorderColumns(["Amount", "Desk", "Area", "Number", "Date", "Flag"]);
        var adapter = (await new PivotDefinitionGrouping().BindAsync(data, Definition(), null))!;
        Assert.That(adapter.Settings.Fields, Is.EqualTo(new[] { "Region", "Desk" }));
        Assert.That(adapter.AvailableFields.First(x => x.Id == "Region").Label, Is.EqualTo("Area"));
    }

    [Test]
    public async Task SavedProjectedKeyAliasesInitializeEditorWithoutRepeatedRebuilds()
    {
        var data = new ArrayBasedPivotData(["Ccy", "Curve", "Book", "Amount"]);
        data.Add(["CHF", "SARON", "CHFX", 1]); data.Add(["CHF", "SARON", "CHFX", 2]);
        var definition = new PivotDefinition
        {
            EnableGrouping = true, PivotType = PivotTypeEnum.CustomQuery, KeyFields = ["Book"],
            DataFields = ["Amount"], GroupingFields = ["_id.Ccy", "_id.Curve"]
        };
        using var state = new PivotDefinitionGrouping();
        var adapter = (await state.BindAsync(data, definition, null))!;
        Assert.That(adapter.Settings.Fields, Is.EqualTo(new[] { "Ccy", "Curve" }));
        var revision = adapter.Revision;
        await state.BindAsync(data, definition, null);
        Assert.That(adapter.Revision, Is.EqualTo(revision));
        state.CaptureSettings();
        Assert.That(definition.GroupingFields, Is.EqualTo(new[] { "Ccy", "Curve" }));
    }

    [Test]
    public async Task SuppliedAdapterWinsEvenWhenDefinitionGroupingIsDisabled()
    {
        var data = Data();
        var definition = Definition();
        definition.EnableGrouping = false;
        var supplied = new PivotTableGroupingAdapter();
        await supplied.SetSettingsAsync(new() { Fields = ["Number"], HideRepeatedKeys = true });
        Assert.That(await new PivotDefinitionGrouping().BindAsync(data, definition, supplied), Is.SameAs(supplied));
        Assert.That(supplied.Settings.Fields, Is.EqualTo(new[] { "Number" }));
        Assert.That(supplied.Settings.HideRepeatedKeys, Is.True);
    }

    [Test]
    public async Task InteractiveEditorUpdatesSaveTargetAndReloadRestoresOrder()
    {
        var saved = Definition();
        var executed = saved.Clone();
        var state = new PivotDefinitionGrouping();
        var changes = 0;
        var adapter = (await state.BindAsync(Data(), executed, null, saved,
            () => { changes++; return Task.CompletedTask; }))!;
        await adapter.SetSettingsAsync(adapter.Settings with { Fields = ["Desk", "Number", "Region"] });
        Assert.That(saved.EnableGrouping, Is.True);
        Assert.That(saved.GroupingFields, Is.EqualTo(new[] { "Desk", "Number", "Region" }));
        Assert.That(executed.GroupingFields, Is.EqualTo(saved.GroupingFields));
        Assert.That(saved.GroupingFields, Is.Not.SameAs(executed.GroupingFields));
        Assert.That(changes, Is.EqualTo(1));
        var reloaded = Newtonsoft.Json.JsonConvert.DeserializeObject<PivotDefinition>(
            Newtonsoft.Json.JsonConvert.SerializeObject(saved))!;
        var restored = (await new PivotDefinitionGrouping().BindAsync(Data(), reloaded, null))!;
        Assert.That(restored.Settings.Fields, Is.EqualTo(saved.GroupingFields));
        await restored.SetSettingsAsync(restored.Settings with { Fields = [] });
        Assert.That(reloaded.EnableGrouping, Is.False);
        Assert.That(await new PivotDefinitionGrouping().BindAsync(Data(), reloaded, null), Is.Null);
    }

    [Test]
    public async Task SavingCapturesAutomaticallySelectedStringKeysWithoutEditorInteraction()
    {
        using var state = new PivotDefinitionGrouping();
        var saved = Definition();
        var executed = saved.Clone();
        await state.BindAsync(Data(), executed, null, saved);
        Assert.That(saved.GroupingFields, Is.Empty);
        state.CaptureSettings();
        Assert.That(saved.GroupingFields, Is.EqualTo(new[] { "Region", "Desk" }));
        Assert.That(executed.GroupingFields, Is.EqualTo(saved.GroupingFields));
        Assert.That(saved.EnableGrouping, Is.True);
    }

    [Test]
    public async Task SavingDoesNotOverwriteNewOptionsForAnUnrefreshedPivot()
    {
        using var state = new PivotDefinitionGrouping();
        var saved = Definition();
        await state.BindAsync(Data(), saved.Clone(), null, saved);
        saved.EnableGrouping = false;
        saved.GroupingFields = ["Number"];
        state.CaptureSettings();
        Assert.That(saved.EnableGrouping, Is.False);
        Assert.That(saved.GroupingFields, Is.EqualTo(new[] { "Number" }));
    }

    [Test]
    public async Task SuppliedEditorLoadsSavedFieldsPreservesCallbacksAndDetachesOnReplacementAndDisposal()
    {
        using var state = new PivotDefinitionGrouping();
        var saved = Definition();
        saved.GroupingFields = ["Desk", "Number"];
        var supplied = new PivotTableGroupingAdapter();
        var calls = 0;
        supplied.SettingsChanged = _ => { calls++; return Task.CompletedTask; };
        var bound = (await state.BindAsync(Data(), saved, supplied))!;
        Assert.That(bound, Is.SameAs(supplied));
        Assert.That(bound.Settings.Fields, Is.EqualTo(new[] { "Desk", "Number" }));
        await bound.SetSettingsAsync(bound.Settings with { Fields = ["Number", "Region"] });
        Assert.That(saved.GroupingFields, Is.EqualTo(new[] { "Number", "Region" }));
        Assert.That(calls, Is.EqualTo(2));
        var other = Definition();
        other.Name = "Other";
        var replacement = (await state.BindAsync(Data(), other, null, saved))!;
        await supplied.SetSettingsAsync(supplied.Settings with { Fields = ["Desk"] });
        Assert.That(other.GroupingFields, Is.Empty);
        Assert.That(saved.GroupingFields, Is.EqualTo(new[] { "Number", "Region" }));
        await replacement.SetSettingsAsync(replacement.Settings with { Fields = ["Number"] });
        Assert.That(saved.GroupingFields, Is.EqualTo(new[] { "Number", "Region" }));
        state.Dispose();
        await replacement.SetSettingsAsync(replacement.Settings with { Fields = ["Desk"] });
        Assert.That(other.GroupingFields, Is.EqualTo(new[] { "Number" }));
    }

    [TestCase(typeof(PivotTableComponent), "CurrentPivot")]
    [TestCase(typeof(ReadOnlyPivotTable), "PivotDef")]
    public async Task PivotTablesAutomaticallyBindDefinitionGrouping(Type type, string definitionParameter)
    {
        var component = (ComponentBase)Activator.CreateInstance(type)!;
        var definition = Definition();
        ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            ["PivotData"] = Data(), [definitionParameter] = definition
        }).SetParameterProperties(component);
        var onParameters = type.GetMethod("OnParametersSetAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
        await (Task)onParameters.Invoke(component, null)!;
        var bound = type.GetProperty("BoundGrouping", BindingFlags.Instance | BindingFlags.NonPublic)!;
        Assert.That(((ITableGroupingAdapter)bound.GetValue(component)!).Settings.Fields,
            Is.EqualTo(new[] { "Region", "Desk" }));
        definition.EnableGrouping = false;
        await (Task)onParameters.Invoke(component, null)!;
        Assert.That(bound.GetValue(component), Is.Null);
    }

    [Test]
    public async Task OptionsRenderToggleAndNormalizeOrderedFields()
    {
        await using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var definition = Definition();
        definition.GroupingFields = ["Desk", "Number"];
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<PivotOptionsComponent>(ParameterView.FromDictionary(
                new Dictionary<string, object?> { ["Pivot"] = definition }));
            Assert.That(root.ToHtmlString(), Does.Contain("enableGrouping").And.Contain("groupingFields")
                .And.Contain("string keys"));
            definition.EnableGrouping = false;
            var flat = await renderer.RenderComponentAsync<PivotOptionsComponent>(ParameterView.FromDictionary(
                new Dictionary<string, object?> { ["Pivot"] = definition }));
            Assert.That(flat.ToHtmlString(), Does.Contain("enableGrouping").And.Not.Contain("id=\"groupingFields\""));
        });
        var options = new PivotOptionsComponent();
        ParameterView.FromDictionary(new Dictionary<string, object?> { ["Pivot"] = definition })
            .SetParameterProperties(options);
        var fields = typeof(PivotOptionsComponent).GetProperty("GroupingFields", BindingFlags.Instance | BindingFlags.NonPublic)!;
        fields.SetValue(options, " Desk \r\n\n Number \n");
        Assert.That(definition.GroupingFields, Is.EqualTo(new[] { "Desk", "Number" }));
        fields.SetValue(options, "");
        Assert.That(definition.GroupingFields, Is.Empty);
    }
}
