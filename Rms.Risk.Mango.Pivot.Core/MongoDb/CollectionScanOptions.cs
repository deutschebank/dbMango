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
namespace Rms.Risk.Mango.Pivot.Core.MongoDb;

/// <summary>Cursor batching and server execution bounds for explicit collection scans.</summary>
public sealed record CollectionScanOptions(int BatchSize, TimeSpan MaxTime)
{
    /// <summary>Rejects invalid or unbounded server-side execution settings.</summary>
    public void Validate()
    {
        if (BatchSize is < 1 or > 1000) throw new ArgumentOutOfRangeException(nameof(BatchSize));
        if (MaxTime <= TimeSpan.Zero || MaxTime > TimeSpan.FromHours(1)) throw new ArgumentOutOfRangeException(nameof(MaxTime));
    }
}
