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

using Rms.Risk.Mango.Pivot.Core.MongoDb;

namespace Rms.Risk.Mango.Interfaces;

/// <summary>Loads collection statistics for a user's selected database.</summary>
public interface IMongoCollectionStatsService
{
    /// <summary>Retrieves collection statistics and reports entries as they are loaded.</summary>
    /// <param name="user">The session identifying the database and instance.</param>
    /// <param name="callback">The callback invoked for a loaded statistics entry.</param>
    /// <param name="token">A cancellation token for the operation.</param>
    /// <returns>Statistics keyed by collection name.</returns>
    Task<Dictionary<string, CollectionStats>> LoadCollStats(IUserSession user, Func<CollectionStats, CancellationToken, Task> callback, CancellationToken token);
}