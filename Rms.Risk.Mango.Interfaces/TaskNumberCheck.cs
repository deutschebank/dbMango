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
namespace Rms.Risk.Mango.Interfaces;

/// <summary>Coordinates validation and entry of a session's task number.</summary>
public static class TaskNumberCheck
{
    /// <summary>Returns the current valid task number or requests and validates a replacement.</summary>
    /// <param name="session">The session whose task number is checked and updated.</param>
    /// <param name="requestTicket">Requests a task number, receiving the current value if present.</param>
    /// <param name="reportError">Reports a failed validation of the requested number.</param>
    /// <param name="checkExtraInfo">Whether validation should include extra information.</param>
    /// <returns>The valid task number, or null if entry is cancelled or validation fails.</returns>
    public static async Task<string?> GetTicket(
        IUserSession session,
        Func<string?, Task<string?>> requestTicket,
        Func<string, Task> reportError,
        bool checkExtraInfo = true)
    {
        if (await session.HasValidTask(checkExtraInfo))
            return session.TaskNumber;

        var ticket = await requestTicket(session.TaskNumber);
        if (string.IsNullOrWhiteSpace(ticket))
            return null;
        session.TaskNumber = ticket;
        if (await session.HasValidTask(checkExtraInfo))
            return session.TaskNumber;

        await reportError(session.TaskCheckError ?? $"The given task number is not valid: {ticket}");
        return null;
    }
}
