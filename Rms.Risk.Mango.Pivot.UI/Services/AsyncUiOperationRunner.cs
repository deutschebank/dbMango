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
using Rms.Risk.Mango.Pivot.UI.Controls;

namespace Rms.Risk.Mango.Pivot.UI.Services;

/// <summary>Runs an async UI operation with busy-state toggling, rendering, and modal exception reporting.</summary>
public static class AsyncUiOperationRunner
{
    /// <summary>Executes <paramref name="operation"/> while toggling busy state and displaying exceptions in a modal dialog.</summary>
    public static async Task RunAsync(
        Action<bool> setBusy,
        Func<Task> render,
        Func<Task> operation,
        IModalService modal,
        string errorTitle)
    {
        try
        {
            setBusy(true);
            await render();
            await operation();
        }
        catch (Exception e)
        {
            await ModalDialogUtils.ShowExceptionDialog(modal, errorTitle, e);
        }
        finally
        {
            setBusy(false);
            await render();
        }
    }
}
