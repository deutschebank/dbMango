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

/// <summary>AFH sort stage, serialized as a MongoDB sort stage.</summary>
public class AstStageSortBy : AstStage
{
    /// <summary>Creates an empty sort stage.</summary>
    public AstStageSortBy()
    {
    }

    /// <summary>Creates a sort stage from ordered sort fields.</summary>
    public AstStageSortBy(IEnumerable<AstSortField> fields)
    {
        foreach (var field in fields)
            Add(field);
    }

    /// <summary>Sort fields in priority order.</summary>
    public IReadOnlyList<AstSortField> Fields => Children.OfType<AstSortField>().ToList();

    /// <inheritdoc />
    public override void Append(StringBuilder sb, int indent)
    {
        sb.AppendLine($"{Spaces(indent)}SORT BY");
        var first = true;
        foreach (var field in Fields)
        {
            if ( !first )
                sb.AppendLine(",");
            else
                first = false;

            sb.Append(Spaces(indent + 1));
            field.Append(sb, indent + 1);
        }
        sb.AppendLine();
    }

    /// <inheritdoc />
    public override JsonNode? AsJson()
    {
        var fields = new JsonObject();
        foreach (var field in Fields)
            fields.Add(field.Name, JsonValue.Create(field.Order == AstSortField.SortOrder.Descending ? -1 : 1));

        var stage = new JsonObject([ new("$sort", fields)]);
        return ApplyOptions(stage);
    }
}
