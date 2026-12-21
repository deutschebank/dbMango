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
using System.Collections.Concurrent;

namespace Rms.Risk.Mango.Pivot.Core.Models;

internal static class ExpiringCacheCore
{
    public static void RemoveExpired<TKey, TValue>(
        ConcurrentDictionary<TKey, (TValue Value, DateTime Expiration)> store,
        Action<TValue>? onRemoved = null)
        where TKey : notnull
    {
        var now = DateTime.UtcNow;
        foreach (var pair in store)
        {
            if (pair.Value.Expiration <= now && store.TryRemove(pair.Key, out var removed))
            {
                onRemoved?.Invoke(removed.Value);
            }
        }
    }
}
