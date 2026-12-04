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
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Antlr4.Runtime;
using Antlr4.Runtime.Tree;
using Rms.Risk.Mango.Language.Ast;

namespace Rms.Risk.Mango.Language;

/// <summary>Symbolic parameters with source positions and expression/member roles, independent of parameter names.</summary>
public sealed class AggregationTemplate
{
    private enum Placement { Value, Members, Expression, Fields }
    private sealed record Slot(string Token, int Start, int Length, Placement Placement)
    {
        public string Marker { get; } = "__mango_parameter_" + Guid.NewGuid().ToString("N");
        public string Assignment => new AstLetExpression(new AstExpressionVariable(Marker + "_value"), Marker).AsText().Trim();
        public bool IsMember => Placement is Placement.Members or Placement.Fields;
        public string Json => IsMember ? $"\"{Marker}\":\"${Marker}_value\"" : $"{{\"{Marker}\":1}}";
        public string Source => Placement switch
        {
            Placement.Fields => Assignment,
            Placement.Expression => "JSON " + Json,
            _ => Json
        };
    }

    private readonly IReadOnlyList<Slot> _slots;
    private AggregationTemplate(string source, IReadOnlyList<Slot> slots)
    {
        _slots = slots;
        var result = new StringBuilder();
        var start = 0;
        foreach (var slot in slots)
        {
            result.Append(source, start, slot.Start - start).Append(slot.Source);
            start = slot.Start + slot.Length;
        }
        ParsingSource = result.Append(source, start, source.Length - start).ToString();
    }

    /// <summary>Source with temporary, per-occurrence symbolic nodes suitable for the executable parser.</summary>
    public string ParsingSource { get; }

    /// <summary>Reads JSON member and value parameters without interpreting their names or expanding their values.</summary>
    public static AggregationTemplate Json(string source)
    {
        if (HasLegacyParameters(source))
            throw new InvalidOperationException("JSON templates require bare parameters, not legacy AFH comment parameters.");
        return new(source, Tokens(source)
            .Select(t => new Slot(t.Token, t.Start, t.Length, t.Member ? Placement.Members : Placement.Value)).ToArray());
    }

    /// <summary>Reads parameter nodes from the AFH grammar, including nested JSON and field lists.</summary>
    public static AggregationTemplate Afh(string source)
    {
        var legacy = Tokens(source).FirstOrDefault(t => t.Legacy);
        if (legacy != null)
            throw new InvalidOperationException($"Legacy comment parameter {legacy.Token} cannot be converted implicitly. Use a bare parameter in its intended expression or field list.");
        var lexer = new MongoAggregationForHumansLexer(new AntlrInputStream(source));
        lexer.RemoveErrorListeners();
        lexer.AddErrorListener(new ErrorListener<int>("lexer"));
        var parser = new MongoAggregationForHumansParser(new CommonTokenStream(lexer));
        parser.RemoveErrorListeners();
        parser.AddErrorListener(new ErrorListener<IToken>("parser"));
        var tree = parser.file();
        var slots = new List<Slot>();
        Visit(tree);
        return new(source, slots);

        void Visit(IParseTree node)
        {
            if (node is MongoAggregationForHumansParser.ParameterContext parameter)
            {
                var parent = (ParserRuleContext)parameter.Parent;
                var placement = parent switch
                {
                    MongoAggregationForHumansParser.LetParameterContext => Placement.Fields,
                    MongoAggregationForHumansParser.AtomContext => Placement.Expression,
                    MongoAggregationForHumansParser.PairContext => Placement.Members,
                    MongoAggregationForHumansParser.ValueContext => Placement.Value,
                    _ => throw new InvalidOperationException($"Unsupported parameter position: {parameter.GetText()}")
                };
                var context = placement is Placement.Fields or Placement.Expression ? parent : parameter;
                slots.Add(new(parameter.GetText(), context.Start.StartIndex,
                    context.Stop.StopIndex + 1 - context.Start.StartIndex, placement));
                return;
            }
            for (var i = 0; i < node.ChildCount; i++) Visit(node.GetChild(i));
        }
    }

    /// <summary>Restores unresolved parameters at their symbolic JSON value/member positions.</summary>
    public string RestoreJson(string json)
    {
        EnsurePresent(json);
        foreach (var slot in _slots)
            json = Regex.Replace(json, JsonPattern(slot), _ => slot.Token);
        EnsureRestored(json);
        return json;
    }

    /// <summary>Restores unresolved parameters in native AFH or nested raw JSON without moving them.</summary>
    public string RestoreAfh(string source)
    {
        EnsurePresent(source);
        foreach (var slot in _slots)
        {
            source = source.Replace(slot.Marker + "_predicate", slot.Token, StringComparison.Ordinal);
            if (slot.IsMember) source = source.Replace(slot.Assignment, slot.Token, StringComparison.Ordinal);
            else
            {
                source = Regex.Replace(source, @"\bJSON\s*" + JsonPattern(slot), _ => slot.Token);
                source = Regex.Replace(source, @"\b" + slot.Marker + @"\s*:\s*1\b", _ => slot.Token);
            }
            source = Regex.Replace(source, JsonPattern(slot), _ => slot.Token);
        }
        EnsureRestored(source);
        return source;
    }

    /// <summary>Whether unresolved literal-only stage arguments must remain in raw JSON rather than native AFH.</summary>
    public bool RequiresRawStage(JsonObject stage)
    {
        var operation = stage.Single();
        var body = operation.Value;
        var literalFields = operation.Key switch
        {
            "$sample" => new[] { "size" },
            "$bucket" => ["boundaries", "default"],
            "$bucketAuto" => ["buckets", "granularity"],
            "$lookup" => ["from", "as", "localField", "foreignField"],
            "$graphLookup" => ["from", "as", "connectFromField", "connectToField", "maxDepth", "depthField"],
            "$geoNear" => ["distanceField", "key", "minDistance", "maxDistance", "spherical"],
            "$densify" => ["field", "partitionByFields"],
            "$fill" or "$setWindowFields" => ["partitionByFields", "sortBy"],
            "$merge" => ["into", "on", "whenNotMatched"],
            "$out" => ["db", "coll"],
            "$unionWith" => ["coll"],
            _ => []
        };
        if (operation.Key is "$limit" or "$skip" or "$count" or "$unset" or "$sort" or "$unwind"
            or "$indexStats" or "$changeStreamSplitLargeEvent" or "$shardedDataDistribution")
            return ContainsParameter(body);
        if (IsParameter(body))
            return operation.Key is not ("$match" or "$replaceWith" or "$sortByCount" or "$redact" or "$documents");
        if (body is JsonObject obj)
        {
            if (literalFields.Any(field => ContainsParameter(obj[field]))) return true;
            if (operation.Key is "$lookup" or "$unionWith" && IsParameter(obj["pipeline"]) ||
                operation.Key == "$facet" && obj.Any(branch => IsParameter(branch.Value)) ||
                operation.Key == "$merge" && IsParameter(obj["whenMatched"]))
                return true;
            if (operation.Key == "$densify" && obj["range"] is JsonObject range &&
                (ContainsParameter(range["step"]) || ContainsParameter(range["unit"]) || IsParameter(range["bounds"])))
                return true;
            if (operation.Key is "$fill" or "$setWindowFields" && obj["output"] is JsonObject output &&
                (output.Any(field => _slots.Any(slot => slot.IsMember && slot.Marker == field.Key)) ||
                 output.Any(field => field.Value is JsonObject entry &&
                     ContainsParameter(operation.Key == "$fill" ? entry["method"] : entry["window"]))))
                return true;
        }
        return NestedStageRequiresRaw(body);
    }

    private bool IsParameter(JsonNode? node) => node is JsonObject { Count: 1 } obj &&
        _slots.Any(slot => !slot.IsMember && slot.Marker == obj.First().Key);

    private bool ContainsParameter(JsonNode? node) => node switch
    {
        JsonObject obj => obj.Any(pair => _slots.Any(slot => slot.Marker == pair.Key) || ContainsParameter(pair.Value)),
        JsonArray array => array.Any(ContainsParameter),
        _ => false
    };

    private bool NestedStageRequiresRaw(JsonNode? node) => node switch
    {
        JsonObject obj => obj.Count == 1 && IsStageOperator(obj.First().Key)
            ? RequiresRawStage(obj) : obj.Any(pair => NestedStageRequiresRaw(pair.Value)),
        JsonArray array => array.Any(NestedStageRequiresRaw),
        _ => false
    };

    private static bool IsStageOperator(string name) => AstStageStructured.StageNames.Contains(name) ||
        AstStageRawBody.Keywords.ContainsKey(name) || name is "$limit" or "$skip" or "$sample" or "$count" or "$unset"
            or "$sortByCount" or "$redact" or "$replaceRoot" or "$replaceWith" or "$addFields" or "$set"
            or "$bucket" or "$bucketAuto" or "$facet" or "$project" or "$match" or "$group" or "$sort" or "$unwind" or "$lookup";

    /// <summary>Formats a match as native AFH predicates with parameters kept in their logical scope.</summary>
    public string MatchText(JsonObject predicate)
    {
        var slots = _slots.ToDictionary(slot => slot.Marker, StringComparer.Ordinal);
        var expression = Parsers.AggregationPipelineParser.ParsePredicate(predicate, obj =>
            obj.Count == 1 && slots.TryGetValue(obj.First().Key, out var slot) ? new ParameterExpression(slot) : null);
        return RestoreAfh("WHERE " + expression.AsText().Trim());
    }

    private sealed class ParameterExpression(Slot slot) : AstExpression
    {
        public override void Append(StringBuilder sb, int indent) => sb.Append(slot.Marker + "_predicate");
        public override JsonNode? AsJson() => JsonNode.Parse(slot.IsMember ? "{" + slot.Json + "}" : slot.Json);
    }

    /// <summary>Expands each parameter in its parsed position, splicing objects only at member slots.</summary>
    public JsonNode Resolve(JsonNode json, Func<string, JsonNode> resolve)
    {
        var slots = _slots.ToDictionary(s => s.Marker, StringComparer.Ordinal);
        var used = new HashSet<string>(StringComparer.Ordinal);
        var result = Visit(json);
        if (used.Count != slots.Count) throw new InvalidOperationException("The aggregation parser did not preserve every parameter position.");
        return result;

        JsonNode Visit(JsonNode node)
        {
            if (node is JsonArray array)
                return new JsonArray(array.Select(v => v == null ? null : Visit(v)).ToArray());
            if (node is not JsonObject obj) return node.DeepClone();
            if (obj.Count == 1 && slots.TryGetValue(obj.First().Key, out var value) && !value.IsMember)
            {
                used.Add(value.Marker);
                return resolve(value.Token).DeepClone();
            }
            var result = new JsonObject();
            foreach (var pair in obj)
            {
                if (slots.TryGetValue(pair.Key, out var member))
                {
                    if (!member.IsMember || resolve(member.Token) is not JsonObject fields)
                        throw new InvalidOperationException($"{member.Token} must resolve to object members in this position.");
                    used.Add(member.Marker);
                    foreach (var field in fields) result.Add(field.Key, field.Value?.DeepClone());
                }
                else result.Add(pair.Key, pair.Value == null ? null : Visit(pair.Value));
            }
            return result;
        }
    }

    /// <summary>Returns parameter names, excluding quoted lookalikes and ordinary comments.</summary>
    public static IReadOnlyList<string> Names(string source, bool includeLegacy = true)
        => Tokens(source).Where(t => includeLegacy || !t.Legacy).Select(t => t.Token[1..^1]).Distinct(StringComparer.Ordinal).ToArray();

    /// <summary>Whether this source contains a legacy comment parameter.</summary>
    public static bool HasLegacyParameters(string source) => Tokens(source).Any(t => t.Legacy);

    /// <summary>Resolves existing legacy comments in place, without changing quoted strings or ordinary comments.</summary>
    public static string ResolveLegacy(string source, Func<string, bool, string> resolve)
    {
        var result = new StringBuilder();
        var start = 0;
        foreach (var token in Tokens(source).Where(t => t.Legacy))
        {
            result.Append(source, start, token.Start - start).Append(resolve(token.Token, token.Member));
            start = token.Start + token.Length;
        }
        return result.Append(source, start, source.Length - start).ToString();
    }

    /// <summary>Expands JSON parameters in place, removing separators only for empty member lists.</summary>
    public static string ResolveJsonSource(string source, Func<string, bool, string> resolve)
    {
        var edits = new SortedDictionary<int, (int Length, string Text)>();
        foreach (var token in Tokens(source).Where(t => !t.Legacy))
        {
            var replacement = resolve(token.Token, token.Member);
            edits.Add(token.Start, (token.Length, replacement));
            if (replacement.Length == 0 && token.Member)
            {
                if (token.Previous >= 0 && source[token.Previous] == ',')
                    edits.TryAdd(token.Previous, (1, ""));
                else
                {
                    var next = SkipTrivia(source, token.Start + token.Length);
                    if (next < source.Length && source[next] == ',') edits.TryAdd(next, (1, ""));
                }
            }
        }
        var result = new StringBuilder();
        var start = 0;
        foreach (var edit in edits)
        {
            result.Append(source, start, edit.Key - start).Append(edit.Value.Text);
            start = edit.Key + edit.Value.Length;
        }
        return result.Append(source, start, source.Length - start).ToString();
    }

    private static int SkipTrivia(string source, int index)
    {
        while (index < source.Length)
        {
            if (char.IsWhiteSpace(source[index])) { index++; continue; }
            if (source.AsSpan(index).StartsWith("//"))
            {
                while (index < source.Length && source[index] is not ('\r' or '\n')) index++;
                continue;
            }
            if (!source.AsSpan(index).StartsWith("/*")) break;
            var close = source.IndexOf("*/", index + 2, StringComparison.Ordinal);
            if (close < 0) throw new ArgumentException("Unterminated comment in query template.");
            index = close + 2;
        }
        return index;
    }

    private static string JsonPattern(Slot slot) => slot.IsMember
        ? "\"" + slot.Marker + "\"" + @"\s*:\s*""\$" + slot.Marker + "_value\""
        : @"\{\s*""" + slot.Marker + @"""\s*:\s*1\s*\}";

    private void EnsureRestored(string source)
    {
        if (_slots.Any(s => source.Contains(s.Marker, StringComparison.Ordinal)))
            throw new InvalidOperationException("The aggregation formatter changed a symbolic parameter position.");
    }

    private void EnsurePresent(string source)
    {
        if (_slots.Any(s => !source.Contains(s.Marker, StringComparison.Ordinal)))
            throw new InvalidOperationException("The aggregation formatter dropped a parameter position.");
    }

    private sealed record Lexeme(string Token, int Start, int Length, bool Member, bool Legacy, int Previous);
    private static IEnumerable<Lexeme> Tokens(string source)
    {
        var containers = new Stack<char>();
        var previous = '\0';
        var previousIndex = -1;
        for (var i = 0; i < source.Length; i++)
        {
            var c = source[i];
            if (char.IsWhiteSpace(c)) continue;
            if (c is '"' or '\'')
            {
                var quote = c;
                var closed = false;
                while (++i < source.Length)
                {
                    if (source[i] == '\\') { i++; continue; }
                    if (source[i] == quote) { closed = true; break; }
                }
                if (!closed) throw new ArgumentException("Unterminated string in query template.");
                previous = quote;
                previousIndex = i;
                continue;
            }
            if (source.AsSpan(i).StartsWith("//"))
            {
                while (i < source.Length && source[i] is not ('\r' or '\n')) i++;
                continue;
            }
            var legacy = source.AsSpan(i).StartsWith("/*");
            var start = legacy ? i + 2 : i;
            var close = source.IndexOf(']', start);
            if (start < source.Length && source[start] == '[' && close > start + 1 &&
                source[start + 1] is >= 'A' and <= 'Z' or '_' &&
                source[(start + 1)..close].All(ch => ch is >= 'A' and <= 'Z' or >= '0' and <= '9' or '_') &&
                (!legacy || source.AsSpan(close + 1).StartsWith("*/")))
            {
                var length = close + (legacy ? 3 : 1) - i;
                yield return new(source[start..(close + 1)], i, length,
                    containers.TryPeek(out var container) && container == '{' && previous is '{' or ',', legacy, previousIndex);
                i += length - 1;
                if (!legacy) { previous = ']'; previousIndex = i; }
                continue;
            }
            if (legacy)
            {
                var end = source.IndexOf("*/", i + 2, StringComparison.Ordinal);
                if (end < 0) throw new ArgumentException("Unterminated comment in query template.");
                i = end + 1;
                continue;
            }
            if (c is '{' or '[') containers.Push(c);
            else if (c is '}' or ']' && containers.Count > 0) containers.Pop();
            previous = c;
            previousIndex = i;
        }
    }
}
