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
namespace Rms.Risk.Mango.Language.Ast;

/// <summary>AFH expression containing a raw JSON value.</summary>
/// <param name="value">JSON value copied into the expression.</param>
public sealed class AstExpressionRaw(JsonNode value) : AstExpression
{
    private readonly JsonNode _value = value.DeepClone();
    /// <summary>Returns a copy of the stored JSON value.</summary>
    public JsonNode Value => _value.DeepClone();
    /// <inheritdoc />
    public override void Append(StringBuilder sb, int indent) => sb.Append($"JSON {_value.ToJsonString()}");
    /// <inheritdoc />
    public override JsonNode? AsJson() => _value.DeepClone();
}
