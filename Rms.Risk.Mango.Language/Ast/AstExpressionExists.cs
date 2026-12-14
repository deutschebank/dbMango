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

/// <summary>Represents a field-existence test.</summary>
public class AstExpressionExists : AstExpression
{
    /// <summary>Creates an existence test with an initially empty field name.</summary>
    public AstExpressionExists() {}
    /// <summary>Creates an existence test for a field and expected existence value.</summary>
    public AstExpressionExists(string fieldName, bool exists)
    {
        Name = fieldName;
        Exists = exists;
    }

    /// <summary>Gets the normalized field name.</summary>
    public string Name { get;  internal set{ field = PreprocessFieldName(value); }} = "";
    /// <summary>Gets the expected existence value.</summary>
    public bool Exists { get; internal set;} = false;


    /// <inheritdoc />
    public override void Append(StringBuilder sb, int indent)
    {
        AppendField(sb, Name);
        sb.Append($" EXISTS");
    }

    /// <inheritdoc />
    public override JsonNode? AsJson() => new JsonObject([new("$exists", Exists)]);
}
