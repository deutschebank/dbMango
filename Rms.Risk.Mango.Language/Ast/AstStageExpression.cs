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

/// <summary>Identifies the operation represented by an expression stage.</summary>
public enum ExpressionStageKind
{
    /// <summary>Groups and sorts by frequency.</summary>
    SortByCount,
    /// <summary>Replaces the document using a new root expression.</summary>
    ReplaceRoot,
    /// <summary>Replaces the document with an expression.</summary>
    ReplaceWith,
    /// <summary>Restricts document content using an expression.</summary>
    Redact
}

/// <summary>Represents a pipeline stage whose main input is an expression.</summary>
public sealed class AstStageExpression : AstStage
{
    /// <inheritdoc />
    protected override bool RejectOptionCollisions => true;
    /// <summary>Creates an expression stage of the specified kind.</summary>
    public AstStageExpression(ExpressionStageKind kind, AstExpression expression)
    {
        Kind = kind;
        expression.SetProperty(AstExpressionFunctionCall.WithinFunctionProperty, true);
        Add(expression);
    }

    /// <summary>Gets the operation performed by the stage.</summary>
    public ExpressionStageKind Kind { get; }
    /// <summary>Gets the stage expression.</summary>
    public AstExpression Expression => Children.OfType<AstExpression>().Single();

    /// <inheritdoc />
    public override void Append(StringBuilder sb, int indent)
    {
        sb.Append(Spaces(indent));
        sb.Append(Kind switch
        {
            ExpressionStageKind.SortByCount => "COUNT BY ",
            ExpressionStageKind.ReplaceRoot => "REPLACE ROOT WITH ",
            ExpressionStageKind.ReplaceWith => "REPLACE WITH ",
            ExpressionStageKind.Redact => "REDACT USING ",
            _ => throw new InvalidOperationException($"Unknown expression stage {Kind}.")
        });
        Expression.Append(sb, indent);
        AppendOptions(sb);
        sb.AppendLine();
    }

    /// <inheritdoc />
    public override JsonNode? AsJson()
    {
        var name = Kind switch
        {
            ExpressionStageKind.SortByCount => "$sortByCount",
            ExpressionStageKind.ReplaceRoot => "$replaceRoot",
            ExpressionStageKind.ReplaceWith => "$replaceWith",
            ExpressionStageKind.Redact => "$redact",
            _ => throw new InvalidOperationException($"Unknown expression stage {Kind}.")
        };
        var body = Kind == ExpressionStageKind.ReplaceRoot
            ? new JsonObject { ["newRoot"] = Expression.AsJson() }
            : Expression.AsJson();
        return ApplyOptions(new JsonObject { [name] = body });
    }
}
