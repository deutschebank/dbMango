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

namespace Rms.Risk.Mango.Services;

/// <summary>Coordinates change/task ticket validation prompts for elevated MongoDB operations.</summary>
public interface IElevatedExecutionService
{
    /// <summary>Prompts for and validates a change/task ticket when required by the active database configuration.</summary>
    Task<string?> RequestTicketAsync(
        IUserSession            userSession,
        Func<Func<Task>, Task>  invokeAsync,
        IModalService           modal,
        bool                    checkExtraInfo = true);
}
