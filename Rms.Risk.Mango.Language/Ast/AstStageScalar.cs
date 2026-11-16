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

/// <summary>Identifies a pipeline stage with a scalar argument.</summary>
public enum ScalarStageKind
{
    /// <summary>Limits the number of documents.</summary>
    Limit,
    /// <summary>Skips documents.</summary>
    Skip,
    /// <summary>Samples documents.</summary>
    Sample,
    /// <summary>Counts documents into a named output field.</summary>
    Count
}

/// <summary>Represents a limit, skip, sample or count stage.</summary>
public sealed class AstStageScalar : AstStage
{
    /// <inheritdoc />
    protected override bool RejectOptionCollisions => true;
    /// <summary>Creates a limit, skip or sample stage with the specified amount.</summary>
    public AstStageScalar(ScalarStageKind kind, long amount)
    {
        if (kind == ScalarStageKind.Count)
            throw new ArgumentException("COUNT requires an output name.", nameof(kind));
        if (amount < 0 || (kind == ScalarStageKind.Limit && amount == 0))
            throw new ArgumentOutOfRangeException(nameof(amount), $"{kind} requires {(kind == ScalarStageKind.Limit ? "a positive" : "a nonnegative")} integer.");
        Kind = kind;
        Amount = amount;
    }

    /// <summary>Creates a count stage with the specified output field.</summary>
    public AstStageScalar(string outputName)
    {
        if (string.IsNullOrEmpty(outputName) || outputName.StartsWith('$') || outputName.Contains('.'))
            throw new ArgumentException("COUNT output name must be nonempty, contain no dots and not start with $.", nameof(outputName));
        Kind = ScalarStageKind.Count;
        OutputName = outputName;
    }

    /// <summary>Gets the operation performed by the stage.</summary>
    public ScalarStageKind Kind { get; }
    /// <summary>Gets the numeric argument for a limit, skip or sample stage.</summary>
    public long Amount { get; }
    /// <summary>Gets the output field name for a count stage.</summary>
    public string? OutputName { get; }

    /// <inheritdoc />
    public override void Append(StringBuilder sb, int indent)
    {
        sb.Append(Spaces(indent));
        sb.Append(Kind.ToString().ToUpperInvariant());
        sb.Append(' ');
        if (Kind == ScalarStageKind.Count)
        {
            sb.Append("AS ");
            AppendFieldName(sb, OutputName!);
        }
        else
            sb.Append(Amount.ToString(System.Globalization.CultureInfo.InvariantCulture));
        AppendOptions(sb);
        sb.AppendLine();
    }

    /// <inheritdoc />
    public override JsonNode? AsJson()
    {
        JsonNode? body = Kind switch
        {
            ScalarStageKind.Count => JsonValue.Create(OutputName),
            ScalarStageKind.Sample => new JsonObject { ["size"] = Amount },
            _ => JsonValue.Create(Amount)
        };
        return ApplyOptions(new JsonObject { [$"${Kind.ToString().ToLowerInvariant()}"] = body });
    }
}
