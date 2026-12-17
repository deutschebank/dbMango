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
using Rms.Risk.Mango.Pivot.Core.Models;

namespace Rms.Risk.Mango.Services;

/// <summary>Compatibility entry points for pivot JSON conversion, now provided by the shared core.</summary>
public static class AfhHelpers
{
    private static Func<PivotDefinition, FilterExpressionTree.ExpressionGroup?, Dictionary<string, Type>, Func<string, string>, string>? _prevConvertToJson;

    /// <summary>Registers the compatibility converter; shared-core AFH conversion also works without registration.</summary>
    public static void Init()
    {
        _prevConvertToJson = PivotDefinition.ConvertToJson;
        PivotDefinition.ConvertToJson = ConvertToJson;
    }

    /// <summary>Converts a pivot using its configured shared-core converter.</summary>
    public static string ConvertToJson(PivotDefinition pivot, FilterExpressionTree.ExpressionGroup? extraFilter,
        Dictionary<string, Type> fieldTypes, Func<string, string> getAggregationOperator)
    {
        if (_prevConvertToJson == null)
            throw new ApplicationException("Call AfhHelpers.Init() first");
        return _prevConvertToJson(pivot, extraFilter, fieldTypes, getAggregationOperator);
    }
}
