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

/// <summary>Represents a field and direction in a sort stage.</summary>
public class AstSortField : AstNodeBase
{
    /// <summary>Direction in which a field is sorted.</summary>
    public enum SortOrder
    {
        /// <summary>Sort from smaller to larger values.</summary>
        Ascending,
        /// <summary>Sort from larger to smaller values.</summary>
        Descending
    }
    
    /// <summary>Creates an ascending sort field with an initially empty name.</summary>
    public AstSortField(){}
    /// <summary>Creates a sort field with the specified name and direction.</summary>
    public AstSortField( string name, SortOrder order )
    {
        Name = name;
        Order = order;
    }

    /// <summary>Gets the normalized field name.</summary>
    public string Name { get;  internal set{ field = PreprocessFieldName(value); } } = "";
    /// <summary>Gets the sort direction.</summary>
    public SortOrder Order { get; internal set; } = SortOrder.Ascending;

    /// <inheritdoc />
    public override void Append(StringBuilder sb, int indent)
    {
        sb.Append(Spaces(indent));
        AppendField(sb, Name);

        if ( Order != SortOrder.Ascending )
            sb.Append(" DESC");
    }

    /// <inheritdoc />
    public override JsonNode? AsJson()
    {
        var val = JsonValue.Create(Order == SortOrder.Ascending ? 1 : -1);
        return new JsonObject([new(Name, val)]);
    }
}
