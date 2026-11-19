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
using Rms.Risk.Mango.Pivot.UI.Controls;

namespace Rms.Risk.Mango.Pivot.UI.Pivot;

internal sealed class PivotDefinitionGrouping : IDisposable
{
    private PivotDefinition? _definition;
    private ITableGroupingAdapter? _adapter;
    private bool _supplied;
    private string[] _fields = [];
    private PivotDefinition? _editableDefinition;
    private Func<Task>? _changed;

    public async Task<ITableGroupingAdapter?> BindAsync(
        IPivotedData source, PivotDefinition? definition, ITableGroupingAdapter? supplied,
        PivotDefinition? editableDefinition = null, Func<Task>? changed = null)
    {
        _editableDefinition = editableDefinition != null && definition != null &&
                              editableDefinition.Name == definition.Name && editableDefinition.Group == definition.Group
            ? editableDefinition : null;
        _changed = changed;
        if (definition?.EnableGrouping != true && supplied == null)
        {
            Dispose();
            _definition = null;
            _adapter = null;
            return null;
        }

        var replacing = _adapter == null || !ReferenceEquals(_definition, definition) ||
                        (supplied != null ? !ReferenceEquals(_adapter, supplied) : _supplied);
        if (replacing)
        {
            Dispose();
            _adapter = supplied ?? new PivotTableGroupingAdapter();
            _supplied = supplied != null;
            _definition = definition;
            _fields = [];
        }
        _adapter!.Changed -= SettingsChangedAsync;
        _adapter.Bind(source, definition);
        if (definition?.EnableGrouping == true)
        {
            var fields = definition.GroupingFields.Count > 0
                ? definition.GroupingFields.Select(id =>
                    _adapter is PivotTableGroupingAdapter pivot ? pivot.ResolveKey(id)?.Id ?? id : id).ToArray()
                : _adapter.AvailableFields
                    .Where(field => definition.KeyFields.Contains(field.Id) && IsStringKey(source, field.Column))
                    .Select(field => field.Id).ToArray();
            if (replacing || !_fields.SequenceEqual(fields))
                await _adapter.SetSettingsAsync(_adapter.Settings with { Fields = fields });
        }
        _fields = _adapter.Settings.Fields.ToArray();
        _adapter.Changed += SettingsChangedAsync;
        return _adapter;
    }

    private async Task SettingsChangedAsync()
    {
        if (_definition == null || _adapter == null || _fields.SequenceEqual(_adapter.Settings.Fields))
            return;
        CopySettings(_adapter.Settings.Fields.Count > 0);
        if (_changed != null)
            await _changed();
    }

    public void CaptureSettings()
    {
        if (_definition != null && _adapter != null)
            CopySettings(_adapter.Settings.Fields.Count > 0 || _definition.EnableGrouping, true);
    }

    private void CopySettings(bool enabled, bool preserveEditableChanges = false)
    {
        if (_definition == null || _adapter == null)
            return;
        var updateEditable = _editableDefinition != null && !ReferenceEquals(_editableDefinition, _definition) &&
                             (!preserveEditableChanges ||
                              (_editableDefinition.EnableGrouping == _definition.EnableGrouping &&
                               _editableDefinition.GroupingFields.SequenceEqual(_definition.GroupingFields)));
        _fields = _adapter.Settings.Fields.ToArray();
        _definition.GroupingFields = [.._fields];
        _definition.EnableGrouping = enabled;
        if (updateEditable && _editableDefinition != null)
        {
            _editableDefinition.GroupingFields = [.._fields];
            _editableDefinition.EnableGrouping = _definition.EnableGrouping;
        }

    }

    public void Dispose()
    {
        if (_adapter != null)
            _adapter.Changed -= SettingsChangedAsync;
    }

    private static bool IsStringKey(IPivotedData source, int column)
    {
        if (source.GetColumnType(column) != typeof(string))
            return false;
        // ArrayBasedPivotData reports non-numeric types (including dates/bools) as string.
        for (var row = 0; row < Math.Min(200, source.Count); row++)
            if (source.Get(column, row) is { } value && value is not string)
                return false;
        return true;
    }
}
