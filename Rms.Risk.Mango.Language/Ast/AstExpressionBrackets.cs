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

/// <summary>Represents an explicitly parenthesized expression.</summary>
public class AstExpressionBrackets : AstExpression
{
    /// <summary>Creates a bracket node without an initial expression.</summary>
    public AstExpressionBrackets() {}
    /// <summary>Creates a bracket node containing an expression.</summary>
    public AstExpressionBrackets(AstExpression expression)
    {
        Add(expression);
    }

    /// <summary>Gets the enclosed expression.</summary>
    public AstExpression Expression => Children.OfType<AstExpression>().First();

    /// <inheritdoc />
    public override void Append(StringBuilder sb, int indent)
    {
        sb.Append("(");
        Expression.Append(sb, indent+1);
        sb.Append(")");
    }

    /// <inheritdoc />
    public override JsonNode? AsJson()
    {
        return Expression.AsJson();
    }
}
