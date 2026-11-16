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
﻿namespace Rms.Risk.Mango.Pivot.UI.Controls;

/// <summary>Minimum, maximum, and total values for a numeric column.</summary>
public class MinMax
{
    /// <summary>Smallest observed value.</summary>
    public double MinValue    { get; set; } = double.MaxValue;
    /// <summary>Largest observed value.</summary>
    public double MaxValue    { get; set; } = double.MinValue;
    /// <summary>Smallest observed absolute value.</summary>
    public double AbsMinValue { get; set; } = double.MaxValue;
    /// <summary>Largest observed absolute value.</summary>
    public double AbsMaxValue { get; set; } = double.MinValue;
    /// <summary>Sum of observed values.</summary>
    public double Total       { get; set; }
    /// <summary>Sum of absolute observed values.</summary>
    public double AbsTotal    { get; set; }

    /// <inheritdoc />
    public override string ToString() => $"{MinValue:N0} {MaxValue:N0} {Total:N0} {AbsTotal:N0}";
}

/// <summary>Provides cached numeric aggregates by column name.</summary>
public interface IMinMaxCache
{
    /// <summary>Returns aggregates for the specified column, or null when unavailable.</summary>
    MinMax? TryGet( string columnName );
}