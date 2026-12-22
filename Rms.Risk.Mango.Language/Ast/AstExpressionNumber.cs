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

/// <summary>Represents an integer or floating-point numeric expression.</summary>
public class AstExpressionNumber : AstExpression
{
    private readonly string? _literal;

    /// <summary>Parses an invariant-culture numeric literal and retains its original spelling.</summary>
    public AstExpressionNumber(string value)
    {
        _literal = value;
        if (long.TryParse(value, System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture, out var integer))
        {
            LongValue = integer;
            IsLong = true;
        }
        else
            DoubleValue = double.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
    }


    /// <summary>Creates an integer expression.</summary>
    public AstExpressionNumber(long value)
    {
        LongValue = value;
        IsLong = true;
    }

    /// <summary>Creates a floating-point expression.</summary>
    public AstExpressionNumber(double value)
    {
        DoubleValue = value;
    }

    /// <summary>Gets whether the parsed value is stored as an integer.</summary>
    public bool IsLong { get;}

    /// <summary>Gets the integer value when <see cref="IsLong"/> is true.</summary>
    public long LongValue { get; }
    /// <summary>Gets the floating-point value when <see cref="IsLong"/> is false.</summary>
    public double DoubleValue { get; }

    /// <inheritdoc />
    public override void Append(StringBuilder sb, int indent)
    {
        if (_literal != null)
        {
            sb.Append(_literal);
            return;
        }
        if (IsLong)
            sb.Append(LongValue.ToString(System.Globalization.CultureInfo.InvariantCulture));
        else
            sb.Append(DoubleValue.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <inheritdoc />
    public override JsonNode? AsJson()
    {
        if (_literal != null)
            return JsonNode.Parse(_literal);
        if (IsLong)
            return JsonValue.Create(LongValue);
        else
            return JsonValue.Create(DoubleValue);
    }
}
