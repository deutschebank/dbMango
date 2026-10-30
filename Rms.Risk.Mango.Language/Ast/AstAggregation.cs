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

public enum AggregationSourceKind { Collection, Database, Documents }

public partial class AstAggregation(string source, AggregationSourceKind sourceKind = AggregationSourceKind.Collection) : AstNodeBase
{
    public AggregationSourceKind SourceKind { get; } = sourceKind;
    public string SourceName { get; } = source.Trim('\"');
    public string Collection => SourceKind == AggregationSourceKind.Collection ? SourceName
        : throw new InvalidOperationException("This pipeline requires database-level aggregation, not collection execution.");

    public AstPipeline? Pipeline => Children.OfType<AstPipeline>().FirstOrDefault();

    public override JsonNode? AsJson() => Pipeline?.AsJson();

    public override void Append(StringBuilder sb, int indent) 
    {
        sb.Append("FROM ");
        if (SourceKind == AggregationSourceKind.Documents)
        {
            if (Pipeline?.Stages.FirstOrDefault() is not AstStageStructured { StageName: "$documents" } documents)
                throw new InvalidOperationException("FROM DOCUMENTS requires an initial $documents stage.");
            var value = documents.Body;
            sb.Append($"DOCUMENTS {(value is JsonArray ? value.ToJsonString() : Parsers.AggregationPipelineParser.ParseExpression(value).AsText())}");
        }
        else
        {
            if (SourceKind == AggregationSourceKind.Database) sb.Append("DATABASE ");
            sb.Append(JsonSerializer.Serialize(SourceName));
        }
        sb.AppendLine(" PIPELINE {");
        foreach (var stage in Pipeline?.Stages.Skip(SourceKind == AggregationSourceKind.Documents ? 1 : 0) ?? [])
            stage.Append(sb, indent + 1);
        sb.AppendLine("}");
    }

    public JsonObject AsAggregateCommand()
    {
        return new JsonObject
        {
            ["aggregate"] = SourceKind == AggregationSourceKind.Collection ? JsonValue.Create(SourceName) : JsonValue.Create(1),
            ["pipeline"] = AsJson(),
            ["cursor"] = new JsonObject()
        };
    }
}
