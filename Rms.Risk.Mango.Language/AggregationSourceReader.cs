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
using Antlr4.Runtime;
using Antlr4.Runtime.Tree;

namespace Rms.Risk.Mango.Language;

/// <summary>Reads original AFH stage fragments without formatting away comments or template tokens.</summary>
public static class AggregationSourceReader
{
    /// <summary>Returns the original top-level stage source and source collection.</summary>
    public static (string Collection, IReadOnlyList<string> Stages) Read(string source, bool template = false)
    {
        var lexer = new MongoAggregationForHumansLexer(new AntlrInputStream(source));
        var tokens = new CommonTokenStream(lexer);
        var parser = new MongoAggregationForHumansParser(tokens);
        lexer.RemoveErrorListeners();
        parser.RemoveErrorListeners();
        if (!AggregationTemplate.HasLegacyParameters(source))
        {
            lexer.AddErrorListener(new ErrorListener<int>("lexer"));
            parser.AddErrorListener(new ErrorListener<IToken>("parser"));
        }
        var file = parser.file();
        var pipeline = file.pipeline_def() ?? throw new ArgumentException("Expected FROM and PIPELINE.");
        var stages = new List<ParserRuleContext>();
        Visit(pipeline.stages_list());
        var result = new List<string>();
        for (var i = 0; i < stages.Count; i++)
        {
            var start = i == 0 ? pipeline.Start.StopIndex + 1 : stages[i].Start.StartIndex;
            if (i == 0)
            {
                var brace = source.IndexOf('{', start);
                start = brace + 1;
            }
            var end = i + 1 < stages.Count ? stages[i + 1].Start.StartIndex : pipeline.Stop.StartIndex;
            if (start < 0 || end < start || end > source.Length)
                throw new ArgumentException("Cannot safely identify template stage boundaries. Edit the source text.");
            result.Add(source[start..end].Trim());
        }
        if (result.Count == 0 && source[(source.IndexOf('{') + 1)..].Trim().TrimEnd('}').Trim().Length != 0)
            throw new ArgumentException("Cannot identify stages in this template. Edit the source text.");
        var sourceText = file.source_def()?.GetText() ?? throw new ArgumentException("Missing source.");
        if (sourceText.StartsWith("DATABASE", StringComparison.Ordinal) || sourceText.StartsWith("DOCUMENTS", StringComparison.Ordinal))
            throw new NotSupportedException("The visual editor currently supports collection sources only.");
        var collection = System.Text.Json.JsonSerializer.Deserialize<string>(sourceText)
            ?? throw new ArgumentException("A collection name is required.");
        return (collection, result);

        void Visit(IParseTree? node)
        {
            if (node == null) return;
            if (node is MongoAggregationForHumansParser.Stage_defContext stage)
            {
                stages.Add(stage);
                return;
            }
            for (var i = 0; i < node.ChildCount; i++) Visit(node.GetChild(i));
        }
    }
}
