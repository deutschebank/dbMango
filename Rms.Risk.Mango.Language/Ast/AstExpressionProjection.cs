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

/// <summary>Represents a field with a JSON projection value.</summary>
public class AstExpressionProjection : AstExpression
{
    /// <summary>Creates an initially uninitialized projection.</summary>
    public AstExpressionProjection() {}
    /// <summary>Creates a projection for a field and JSON value.</summary>
    public AstExpressionProjection(string fieldName, JsonNode json )
    {
        Name = fieldName;
        Projection = json;
    }

    /// <summary>Gets the normalized field name.</summary>
    public string Name { get; internal set{ field = PreprocessFieldName(value); }} = "";
    /// <summary>Gets the projection value.</summary>
    public JsonNode Projection { get; internal set;} = JsonValue.Create("<not initialized>");

    /// <inheritdoc />
    public override void Append(StringBuilder sb, int indent)
    {
        AppendField(sb, Name);
        sb.Append($" IS {Projection.ToJsonString()}");
    }

    /// <inheritdoc />
    public override JsonNode? AsJson() => new JsonObject([new(Name, Projection.DeepClone())]);
}
