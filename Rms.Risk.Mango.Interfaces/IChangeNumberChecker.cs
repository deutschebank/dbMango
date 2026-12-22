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
﻿namespace Rms.Risk.Mango.Interfaces;

/// <summary>Describes a change-number check and its permitted implementation window.</summary>
/// <param name="IsValid">Whether the change number passed the check.</param>
/// <param name="ErrorMessage">An explanation when the check fails, if available.</param>
/// <param name="ValidFromUtc">The start of the permitted window in UTC.</param>
/// <param name="ValidToUtc">The end of the permitted window in UTC.</param>
public record CheckerReply(bool IsValid, string? ErrorMessage = null, DateTime ValidFromUtc = default, DateTime ValidToUtc = default);

/// <summary>Checks whether a change or task number can be used by a user.</summary>
public interface IChangeNumberChecker
{
    /// <summary>Checks a task number for the specified user and time.</summary>
    /// <param name="taskNumber">The change or task number to check.</param>
    /// <param name="email">The user's email address.</param>
    /// <param name="info">Optional additional information for the check.</param>
    /// <param name="whenTimeUtc">The UTC time for which the check is requested.</param>
    /// <returns>The check result and, when available, its validity window.</returns>
    Task<CheckerReply> IsValid(string taskNumber, string email, string? info, DateTime whenTimeUtc = default);
}
