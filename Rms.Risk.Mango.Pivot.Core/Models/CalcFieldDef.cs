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

namespace Rms.Risk.Mango.Pivot.Core.Models;

/// <summary>Formula and lookup settings for a calculated pivot field.</summary>
/// <param name="formula">Field formula.</param>
/// <param name="drillDown">Drilldown condition.</param>
/// <param name="lookupDef">Names of required lookup definitions.</param>
/// <param name="aggregationOperator">MongoDB aggregation operator.</param>
[BsonIgnoreExtraElements]
public class CalcFieldDef(string formula, string drillDown, string[]? lookupDef, string aggregationOperator) : ICloneable
{
    /// <summary>Gets or sets the field formula.</summary>
    public string Formula { get; set; } = formula;
    /// <summary>Gets or sets the drilldown condition.</summary>
    public string DrillDown { get; set; } = drillDown;
    /// <summary>Gets or sets the names of required lookups.</summary>
    public string[] LookupDef { get; set; } = lookupDef ?? [];
    /// <summary>Gets or sets the aggregation operator.</summary>
    public string AggregationOperator { get; set; } = aggregationOperator;

    /// <inheritdoc />
    public override string ToString() => $"{AggregationOperator} {Formula}";

    object ICloneable.  Clone() => Clone();
    /// <summary>Creates a shallow copy of the definition.</summary>
    public CalcFieldDef Clone() => (CalcFieldDef)MemberwiseClone();
}