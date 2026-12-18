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
using Blazored.Modal;
using Blazored.Modal.Services;
using Microsoft.AspNetCore.Components;

namespace Rms.Risk.Mango.Shared;

/// <summary>Shared lifecycle for the page-owned Schema Studio dialogs.</summary>
public abstract class SchemaStudioDialogBase : ComponentBase, IDisposable
{
    /// <summary>Pauses mutations while a page operation is running.</summary>
    [Parameter] public bool Busy { get; set; }
    /// <summary>The owning page's current error.</summary>
    [Parameter] public string? Error { get; set; }
    /// <summary>The owning page's current status.</summary>
    [Parameter] public string? Message { get; set; }
    /// <summary>Registers the live dialog with its owning page.</summary>
    [Parameter] public Action<SchemaStudioDialogBase>? Ready { get; set; }
    /// <summary>The repository-standard modal instance.</summary>
    [CascadingParameter] public BlazoredModalInstance Modal { get; set; } = null!;

    private bool _disposed;

    /// <inheritdoc />
    protected override void OnInitialized() => Ready?.Invoke(this);

    /// <summary>Updates dialog parameters as the owning page's job progresses.</summary>
    public Task Refresh(IDictionary<string, object?> parameters) =>
        _disposed ? Task.CompletedTask : InvokeAsync(() => SetParametersAsync(ParameterView.FromDictionary(parameters)));

    /// <summary>Closes the dialog without cancelling the page's job.</summary>
    public Task Close() => Modal.CloseAsync(ModalResult.Ok(true));

    /// <inheritdoc />
    public void Dispose() => _disposed = true;
}
