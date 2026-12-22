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
using MongoDB.Bson.Serialization.Attributes;

namespace Rms.Risk.Mango.Pivot.Core;

/// <summary>Pivot value highlighting mode and bounds.</summary>
[BsonIgnoreExtraElements]
public class Highlighting
{
    /// <summary>Available value highlighting modes.</summary>
    public enum HighlightingMode
    {
        /// <summary>Do not highlight values.</summary>
        Off     = 0,
        /// <summary>Use breaks-based highlighting.</summary>
        Breaks  = 1,
        /// <summary>Display a heat map.</summary>
        HeatMap = 2
    }

    /// <summary>Gets or sets the highlighting mode.</summary>
    public HighlightingMode Mode { get; set; } = HighlightingMode.Off;

    /// <summary>Gets or sets the lower bound.</summary>
    public double MinBound { get; set; } = double.MinValue;
    /// <summary>Gets or sets the upper bound.</summary>
    public double MaxBound { get; set; } = double.MaxValue;
}