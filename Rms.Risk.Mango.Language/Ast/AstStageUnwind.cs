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

/// <summary>Represents a stage that expands an array into separate documents.</summary>
public class AstStageUnwind : AstStage  
{
    /// <inheritdoc />
    protected override bool RejectOptionCollisions => UseStringBody;
    /// <summary>Creates an unwind stage with an initially empty field name.</summary>
    public AstStageUnwind() {}
    /// <summary>Creates an unwind stage for a field, optionally recording the array index.</summary>
    public AstStageUnwind(string fieldName, string? indexName = null)
    {
        Name = fieldName;
        Index = indexName!;
    }

    /// <summary>Gets the normalized array field name.</summary>
    public string Name { get; internal set { field = PreprocessFieldName(value); }} = "";
    /// <summary>Gets the optional output field for the array index.</summary>
    public string? Index { get; internal set { field = PreprocessFieldName(value); }}
    /// <summary>Gets whether documents with null or empty arrays are preserved, if specified.</summary>
    public bool? PreserveNullAndEmptyArrays { get; internal set; }
    /// <summary>Gets whether to emit the string form of the unwind stage.</summary>
    public bool UseStringBody { get; internal set; }

    /// <inheritdoc />
    public override void Append(StringBuilder sb, int indent)
    {
        sb.Append($"{Spaces(indent)}UNWIND ");
        if (UseStringBody) sb.Append(JsonSerializer.Serialize($"${Name}"));
        else AppendField(sb, Name);
        if (!string.IsNullOrWhiteSpace(Index))
        {
            sb.Append(" INDEX ");
            AppendField(sb, Index);
        }
        if (PreserveNullAndEmptyArrays.HasValue)
            sb.Append($" PRESERVE EMPTY {PreserveNullAndEmptyArrays.Value.ToString().ToLowerInvariant()}");
        AppendOptions(sb);
        sb.AppendLine();
    }

    /// <inheritdoc />
    public override JsonNode? AsJson()
    {
        if (UseStringBody)
            return ApplyOptions(new JsonObject { ["$unwind"] = $"${Name}" });
        if (PreserveNullAndEmptyArrays.HasValue)
        {
            var body = new JsonObject { ["path"] = $"${Name}" };
            if (!string.IsNullOrWhiteSpace(Index)) body["includeArrayIndex"] = Index;
            body["preserveNullAndEmptyArrays"] = PreserveNullAndEmptyArrays.Value;
            return ApplyOptions(new JsonObject { ["$unwind"] = body });
        }
        if ( string.IsNullOrWhiteSpace(Index) )
        {
            var res = new JsonObject
            {{ 
                    "$unwind", 
                    new JsonObject
                    {
                        { "path", JsonValue.Create($"${Name}") }
                    }
            }};
            return ApplyOptions(res);
        }
        else
        {
            var res = new JsonObject
            {{ 
                    "$unwind", 
                    new JsonObject
                    {
                        { "path", JsonValue.Create($"${Name}") },
                        { "includeArrayIndex", JsonValue.Create(Index) }
                    }
            }};
            return ApplyOptions(res);
        }
    }
}
