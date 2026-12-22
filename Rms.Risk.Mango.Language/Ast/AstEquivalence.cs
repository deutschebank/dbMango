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

/// <summary>Represents an equality between two field references in a join.</summary>
public class AstEquivalence : AstNodeBase
{
    /// <summary>Creates an equivalence between the supplied field references.</summary>
    public AstEquivalence(AstExpressionVariable left, AstExpressionVariable right)
    {
        Add(left);
        Add(right);
    }

    /// <summary>Gets the local field reference.</summary>
    public AstExpressionVariable Left => Children.OfType<AstExpressionVariable>().First();
    /// <summary>Gets the foreign field reference.</summary>
    public AstExpressionVariable Right => Children.OfType<AstExpressionVariable>().Last();

    /// <inheritdoc />
    public override void Append(StringBuilder sb, int indent)
    {
        sb.Append(Spaces(indent));
        Left.Append(sb, indent + 1);
        sb.Append(" == ");
        Right.Append(sb, indent + 1);
    }

    /// <summary>Throws because a join serializes its equivalences directly.</summary>
    public override JsonNode? AsJson()
        => throw new NotImplementedException();
}
