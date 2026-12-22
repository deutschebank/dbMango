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
using Rms.Risk.Mango.Pivot.Core;

namespace Rms.Risk.Mango.Pivot.UI.Controls;

internal static class NumericColumnSampling
{
    public static bool IsNumeric(IPivotedData source, int column)
    {
        var found = false;
        for (var row = 0; row < Math.Min(200, source.Count); row++)
        {
            var value = source.Get(column, row);
            if (value == null)
                continue;
            if (!MinMaxCache.IsNumeric(value))
                return false;
            found = true;
        }
        return found;
    }

    public static bool IsNumeric(IPivotedData source, string column) =>
        source.GetColumnPositions().TryGetValue(column, out var position) && IsNumeric(source, position);
}
