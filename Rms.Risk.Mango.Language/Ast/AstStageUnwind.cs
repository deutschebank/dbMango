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

public class AstStageUnwind : AstStage  
{
    protected override bool RejectOptionCollisions => UseStringBody;
    public AstStageUnwind() {}
    public AstStageUnwind(string fieldName, string? indexName = null)
    {
        Name = fieldName;
        Index = indexName!;
    }

    public string Name { get; internal set { field = PreprocessFieldName(value); }} = "";
    public string? Index { get; internal set { field = PreprocessFieldName(value); }}
    public bool? PreserveNullAndEmptyArrays { get; internal set; }
    public bool UseStringBody { get; internal set; }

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
