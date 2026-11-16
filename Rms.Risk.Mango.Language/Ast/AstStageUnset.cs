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

/// <summary>AFH stage removing one or more fields.</summary>
public sealed class AstStageUnset : AstStage
{
    /// <summary>Creates an unset stage with scalar or array MongoDB representation.</summary>
    /// <param name="fields">Nonempty field names to remove.</param>
    /// <param name="useArray">Whether to serialize the field names as an array.</param>
    /// <exception cref="ArgumentException">Fields are empty or scalar mode has more than one field.</exception>
    public AstStageUnset(IEnumerable<string> fields, bool useArray = true)
    {
        Fields = fields.ToArray();
        if (Fields.Count == 0 || Fields.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("UNSET requires at least one nonempty field.", nameof(fields));
        if (!useArray && Fields.Count != 1)
            throw new ArgumentException("Scalar UNSET requires exactly one field.", nameof(fields));
        UseArray = useArray;
    }

    /// <summary>Field names to remove.</summary>
    public IReadOnlyList<string> Fields { get; }
    /// <summary>Whether to use an array rather than a scalar in JSON.</summary>
    public bool UseArray { get; }

    /// <inheritdoc />
    public override void Append(StringBuilder sb, int indent)
    {
        sb.Append($"{Spaces(indent)}UNSET ");
        if (!UseArray)
            sb.Append(JsonSerializer.Serialize(Fields[0]));
        else
        {
            for (var index = 0; index < Fields.Count; index++)
            {
                if (index > 0) sb.Append(", ");
                AppendField(sb, Fields[index]);
            }
        }
        sb.AppendLine();
    }

    /// <inheritdoc />
    public override JsonNode? AsJson() => new JsonObject
    {
        ["$unset"] = UseArray
            ? new JsonArray(Fields.Select(field => (JsonNode?)JsonValue.Create(field)).ToArray())
            : JsonValue.Create(Fields[0])
    };
}
