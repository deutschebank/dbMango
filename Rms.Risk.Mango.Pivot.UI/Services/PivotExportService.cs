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
using Blazored.Modal.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Rms.Risk.Mango.Pivot.Core;
using Rms.Risk.Mango.Pivot.UI.Controls;

namespace Rms.Risk.Mango.Pivot.UI.Services;

/// <summary>Copies or downloads pivot data as CSV in the browser.</summary>
public interface IPivotExportService
{
    /// <summary>Serializes pivot data to CSV and copies it to the browser clipboard.</summary>
    Task CopyCsvAsync(IPivotedData? data, IModalService modal);

    /// <summary>Serializes pivot data to CSV and opens a download link in a new browser tab.</summary>
    Task ExportCsvAsync(IPivotedData? data, string destFileName, IModalService modal);
}

/// <summary>Default browser implementation of <see cref="IPivotExportService"/>.</summary>
public sealed class PivotExportService(
    IJSRuntime js,
    IPivotSharingService pivotSharingService,
    NavigationManager navigationManager) : IPivotExportService
{
    /// <inheritdoc />
    public Task CopyCsvAsync(IPivotedData? data, IModalService modal) =>
        PivotExportHelper.CopyCsvAsync(data, js, modal);

    /// <inheritdoc />
    public Task ExportCsvAsync(IPivotedData? data, string destFileName, IModalService modal) =>
        PivotExportHelper.ExportCsvAsync(data, destFileName, js, pivotSharingService, navigationManager, modal);
}

/// <summary>Shared browser CSV copy/export operations for pivot table components.</summary>
public static class PivotExportHelper
{
    /// <summary>Serializes pivot data to CSV and copies it to the browser clipboard.</summary>
    public static async Task CopyCsvAsync(IPivotedData? data, IJSRuntime js, IModalService modal)
    {
        if (data is not { Count: > 0 })
            return;

        try
        {
            var csv = data.CopyToCsv();
            await js.InvokeVoidAsync("DashboardUtils.CopyToClipboard", csv);
        }
        catch (Exception e)
        {
            await ModalDialogUtils.ShowExceptionDialog(modal, "Error copying pivot data", e);
        }
    }

    /// <summary>Serializes pivot data to CSV and opens a download link in a new browser tab.</summary>
    public static async Task ExportCsvAsync(
        IPivotedData? data,
        string destFileName,
        IJSRuntime js,
        IPivotSharingService pivotSharingService,
        NavigationManager navigationManager,
        IModalService modal)
    {
        if (data is not { Count: > 0 })
            return;

        try
        {
            var csv = data.CopyToCsv();
            var url = await pivotSharingService.ExportToCsv(destFileName, csv);
            await js.InvokeVoidAsync("open", $"{navigationManager.BaseUri}{url}", "_blank");
        }
        catch (Exception e)
        {
            await ModalDialogUtils.ShowExceptionDialog(modal, "Error exporting pivot data", e);
        }
    }
}
