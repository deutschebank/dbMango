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

/// <summary>Represents an IN expression with a variable and candidate values.</summary>
public class AstExpressionIn : AstExpression
{
    private string _variable;
    private bool _not;

    /// <summary>Creates an IN expression, retaining the supplied negation flag.</summary>
    public AstExpressionIn(string variable, bool not, IEnumerable<AstExpression> values)
    {
        _variable = variable;
        _not = not;
        foreach (var value in values)
            Add(value);
    }

    /// <summary>Gets the variable being tested.</summary>
    public string Variable => _variable;
    /// <summary>Gets the stored negation flag.</summary>
    public bool Not => _not;
    /// <summary>Gets the candidate expressions.</summary>
    public IReadOnlyList<AstExpression> Values => [.. Children.OfType<AstExpression>()];

    /// <inheritdoc />
    public override void Append(StringBuilder sb, int indent)
    {
        sb.Append($"{Variable} IN ( ");
        bool first = true;
        foreach (var value in Values)
        {
            if ( !first )
                sb.Append(", ");
            else
                first = false;
                
            value.Append(sb, indent);
        }
        sb.Append($" )");
    }    

    /// <inheritdoc />
    public override JsonNode? AsJson() => 
        new JsonObject(
            [
                new(
                    "$in",
                    new JsonArray
                    {
                        new JsonNode?[]{ JsonValue.Create(Variable) }
                        .Concat(Values.Select(x => x.AsJson())
                        )
                    }
                )
            ]
        );

}
