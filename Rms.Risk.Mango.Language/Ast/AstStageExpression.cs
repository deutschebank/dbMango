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

public enum ExpressionStageKind { SortByCount, ReplaceRoot, ReplaceWith, Redact }

public sealed class AstStageExpression : AstStage
{
    protected override bool RejectOptionCollisions => true;
    public AstStageExpression(ExpressionStageKind kind, AstExpression expression)
    {
        Kind = kind;
        expression.SetProperty(AstExpressionFunctionCall.WithinFunctionProperty, true);
        Add(expression);
    }

    public ExpressionStageKind Kind { get; }
    public AstExpression Expression => Children.OfType<AstExpression>().Single();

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
