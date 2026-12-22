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
using Rms.Risk.Mango.Interfaces;
using Rms.Risk.Mango.Pivot.Core;
using Rms.Risk.Mango.Pivot.UI.Controls;

namespace Rms.Risk.Mango.Services;

/// <summary>Default implementation of <see cref="IElevatedExecutionService"/> using <see cref="TaskNumberCheck"/> and Blazored modals.</summary>
public class ElevatedExecutionService : IElevatedExecutionService
{
    /// <inheritdoc />
    public Task<string?> RequestTicketAsync(
        IUserSession           userSession,
        Func<Func<Task>, Task> invokeAsync,
        IModalService          modal,
        bool                   checkExtraInfo = true)
        => CanExecuteCommandAsync(userSession, invokeAsync, modal, checkExtraInfo);

    /// <summary>Static entry point for components and helpers that coordinate ticket prompting without DI.</summary>
    public static async Task<string?> CanExecuteCommandAsync(
        IUserSession           userSession,
        Func<Func<Task>, Task> invokeAsync,
        IModalService          modal,
        bool                   checkExtraInfo = true)
    {
        string? ticket = null;
        await invokeAsync(async () => ticket = await TaskNumberCheck.GetTicket(
            userSession,
            current => ModalDialogUtils.ShowConfirmationDialogWithInput(
                modal,
                "Elevated execution",
                "Please enter a valid task number to continue. It needs to be in execution state and has an open time window.",
                "Valid task number:",
                current),
            error => ModalDialogUtils.ShowInfoDialog(modal, "Execution not allowed", error),
            checkExtraInfo));

        return ticket;
    }
}
