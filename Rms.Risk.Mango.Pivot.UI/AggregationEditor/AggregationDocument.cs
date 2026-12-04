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
using MongoDB.Bson;
using MongoDB.Bson.IO;
using MongoDB.Bson.Serialization;
using Rms.Risk.Mango.Language;
using Rms.Risk.Mango.Language.Ast;
using Rms.Risk.Mango.Pivot.Core.Models;

namespace Rms.Risk.Mango.Pivot.UI.AggregationEditor;

/// <summary>Loss-preserving stage document operations shared by all editor hosts.</summary>
public static class AggregationDocument
{
    private static readonly JsonWriterSettings _json = new() { OutputMode = JsonOutputMode.RelaxedExtendedJson, Indent = true };
    /// <summary>Reads a template, optionally restoring matching visual metadata.</summary>
    public static AggregationEditorState Read(string text, AggregationSyntax syntax, string collection, AggregationEditorState? saved = null)
    {
        if (saved is { Version: 1 } && saved.ExportedText == text && saved.Syntax == syntax)
            return saved.Clone();
        var state = new AggregationEditorState { Syntax = syntax, Collection = collection, ExportedText = text };
        if (string.IsNullOrWhiteSpace(text)) return state;
        if (syntax == AggregationSyntax.Afh)
        {
            var parsed = AggregationSourceReader.Read(text, Placeholders(text).Count > 0);
            state.Collection = parsed.Collection;
            state.Stages = parsed.Stages.Select(s => Create(s, syntax)).ToList();
        }
        else
            state.Stages = SplitJson(text).Select(s => Create(s, syntax)).ToList();
        return state;
    }

    /// <summary>Reads JSON or an AFH script, including leading comments, without expanding parameters.</summary>
    public static AggregationEditorState ReadEither(string text, string collection)
    {
        text = text.TrimStart('\uFEFF');
        var prefix = System.Text.RegularExpressions.Regex.Match(text, @"\A(?:\s|//[^\r\n]*(?:\r?\n|$)|/\*[\s\S]*?\*/)*");
        text = text[prefix.Length..];
        var afh = text.StartsWith("FROM", StringComparison.Ordinal);
        return Read(text, afh ? AggregationSyntax.Afh : AggregationSyntax.Json, collection);
    }

    /// <summary>Formats all stages in the selected syntax while retaining IDs, disabled stages and nested metadata.</summary>
    public static AggregationEditorState Format(AggregationEditorState state, AggregationSyntax syntax)
    {
        var formatted = state.Clone();
        foreach (var stage in All(formatted.Stages))
        {
            var template = AggregationTemplate.Json(Text(stage, AggregationSyntax.Json, state.Collection));
            var document = ParseJsonSource(template.ParsingSource);
            var json = document.ToJson(_json);
            stage.Text = syntax == AggregationSyntax.Json ? template.RestoreJson(json)
                : TemplateAfh(template, document, state.Collection);
            stage.Syntax = syntax;
        }
        return formatted;
    }

    /// <summary>Creates a stage and discovers representable nested pipelines.</summary>
    public static AggregationEditorStage Create(string text, AggregationSyntax syntax)
    {
        var stage = new AggregationEditorStage { Text = text, Syntax = syntax };
        if (Placeholders(text).Count != 0) return stage;
        var doc = Json(stage, "collection");
        Discover(doc, "");
        return stage;

        void Discover(BsonValue value, string path)
        {
            if (value is not BsonDocument obj) return;
            foreach (var e in obj)
            {
                var childPath = path + "/" + Escape(e.Name);
                if (e.Value is BsonArray array && (e.Name == "pipeline" || path.EndsWith("/$facet", StringComparison.Ordinal)))
                    stage.Pipelines[childPath] = array.Select(v => Create(v.ToJson(_json), AggregationSyntax.Json)).ToList();
                else if (e.Value is BsonDocument child) Discover(child, childPath);
            }
        }
    }

    /// <summary>Exports enabled templates in the requested host syntax.</summary>
    public static string Export(AggregationEditorState state, AggregationSyntax syntax, bool remember = false)
    {
        var stages = state.Stages.Where(x => x.Enabled).Select(x => Text(x, syntax, state.Collection));
        var text = syntax == AggregationSyntax.Json ? "[\n" + string.Join(",\n", stages) + "\n]"
            : $"FROM {System.Text.Json.JsonSerializer.Serialize(state.Collection)} PIPELINE {{\n{string.Join("\n", stages)}\n}}";
        if (remember) { state.ExportedText = text; state.Syntax = syntax; }
        return text;
    }

    /// <summary>Returns stage text, falling back to complete DO for lossy AFH formatting.</summary>
    public static string Text(AggregationEditorStage stage, AggregationSyntax syntax, string collection)
    {
        if (stage.Syntax == syntax && stage.Pipelines.Count == 0 &&
            (syntax == AggregationSyntax.Json || Placeholders(stage.Text).Count == 0 || AggregationTemplate.HasLegacyParameters(stage.Text)))
            return stage.Text;
        if (Placeholders(stage.Text).Count > 0)
            return TemplateText(stage, syntax, collection);
        var doc = Json(stage, collection);
        if (syntax == AggregationSyntax.Json) return doc.ToJson(_json);
        if (doc.GetValue("$match", BsonNull.Value) is BsonDocument predicate)
            return AggregationTemplate.Json(doc.ToJson(_json)).MatchText(
                System.Text.Json.Nodes.JsonNode.Parse(predicate.ToJson(_json))!.AsObject());
        var ast = LanguageParser.ParseAggregationJsonToAST(collection, "[" + doc.ToJson(_json) + "]");
        var native = ast.Pipeline!.Stages.Single();
        if (native is AstStageProject { Options: null } project && doc["$project"] is BsonDocument body)
            native = new AstStageProject(
                project.IdFields.Select(field => PreserveReference(field, body.GetValue("_id", BsonNull.Value) as BsonDocument)),
                project.Fields.Select(field => PreserveReference(field, body)), project.Exclude);
        var candidate = native.AsText();
        var roundTrip = LanguageParser.ParseScriptToAST($"FROM \"collection\" PIPELINE {{ {candidate} }}").AsJson()!.ToJsonString();
        return BsonSerializer.Deserialize<BsonArray>(roundTrip)[0].Equals(doc) ? candidate : "DO " + doc.ToJson(_json);

        static AstLet PreserveReference(AstLet field, BsonDocument? body)
        {
            if (string.IsNullOrWhiteSpace(field.Name) && field is AstLetExpression { Expression: AstExpressionVariable variable } &&
                body != null && body.TryGetValue(variable.Name, out var value) && value is BsonString reference &&
                reference.Value == "$" + variable.Name)
                return new AstLetExpression(new AstExpressionBrackets(new AstExpressionVariable(variable.Name)), variable.Name);
            return field;
        }
    }

    private static string TemplateText(AggregationEditorStage stage, AggregationSyntax syntax, string collection)
    {
        if (stage.Syntax == AggregationSyntax.Json)
        {
            var template = AggregationTemplate.Json(stage.Text);
            var doc = ParseJsonSource(template.ParsingSource);
            return TemplateAfh(template, doc, collection);
        }

        var source = $"FROM {System.Text.Json.JsonSerializer.Serialize(collection)} PIPELINE {{ {stage.Text}\n}}";
        var afh = AggregationTemplate.Afh(source);
        var json = BsonSerializer.Deserialize<BsonArray>(LanguageParser.ParseScriptToAST(afh.ParsingSource).AsJson()!.ToJsonString());
        if (json.Count != 1) throw new ArgumentException("Expected exactly one template stage.");
        if (syntax == AggregationSyntax.Afh)
            return json[0].AsBsonDocument.GetValue("$match", BsonNull.Value) is BsonDocument predicate
                ? afh.MatchText(System.Text.Json.Nodes.JsonNode.Parse(predicate.ToJson(_json))!.AsObject()) : stage.Text;
        return afh.RestoreJson(json[0].ToJson(_json));
    }

    private static string TemplateAfh(AggregationTemplate template, BsonDocument document, string collection)
    {
        if (template.RequiresRawStage(System.Text.Json.Nodes.JsonNode.Parse(document.ToJson(_json))!.AsObject()))
            return template.RestoreAfh("DO " + document.ToJson(_json));
        if (document.GetValue("$match", BsonNull.Value) is BsonDocument predicate)
            return template.MatchText(System.Text.Json.Nodes.JsonNode.Parse(predicate.ToJson(_json))!.AsObject());
        return template.RestoreAfh(Text(Create(document.ToJson(_json), AggregationSyntax.Json), AggregationSyntax.Afh, collection));
    }

    /// <summary>Returns executable JSON for a resolved stage.</summary>
    public static BsonDocument Json(AggregationEditorStage stage, string collection)
    {
        var doc = stage.Syntax == AggregationSyntax.Json ? ParseJsonSource(stage.Text)
            : BsonSerializer.Deserialize<BsonArray>(LanguageParser.ParseScriptToAST($"FROM {System.Text.Json.JsonSerializer.Serialize(collection)} PIPELINE {{ {stage.Text}\n}}").AsJson()!.ToJsonString())[0].AsBsonDocument;
        if (doc.ElementCount != 1 || !doc.GetElement(0).Name.StartsWith('$'))
            throw new ArgumentException("A stage must contain exactly one MongoDB operator.");
        foreach (var branch in stage.Pipelines)
        {
            var parts = branch.Key.Split('/').Skip(1).Select(Unescape).ToArray();
            var target = doc;
            foreach (var part in parts[..^1]) target = target[part].AsBsonDocument;
            target[parts[^1]] = new BsonArray(branch.Value.Where(s => s.Enabled).Select(s => Json(s, collection)));
        }
        return doc;
    }

    /// <summary>Builds a contextual prefix, retaining enclosing lookup/facet/union scope.</summary>
    public static AggregationEditorState Prefix(AggregationEditorState state, string stageId)
    {
        var copy = state.Clone();
        if (!Trim(copy.Stages)) throw new ArgumentException("Stage no longer exists.");
        return copy;
        bool Trim(List<AggregationEditorStage> stages)
        {
            for (var i = 0; i < stages.Count; i++)
            {
                var s = stages[i];
                if (s.Id == stageId) { stages.RemoveRange(i + 1, stages.Count - i - 1); return true; }
                foreach (var branch in s.Pipelines.Values)
                    if (Trim(branch)) { stages.RemoveRange(i + 1, stages.Count - i - 1); return true; }
            }
            return false;
        }
    }

    /// <summary>Finds all stages recursively.</summary>
    public static IEnumerable<AggregationEditorStage> All(IEnumerable<AggregationEditorStage> stages)
        => stages.SelectMany(s => new[] { s }.Concat(s.Pipelines.Values.SelectMany(All)));

    /// <summary>Finds enabled stages without entering disabled containers.</summary>
    public static IEnumerable<AggregationEditorStage> Enabled(IEnumerable<AggregationEditorStage> stages)
        => stages.Where(s => s.Enabled).SelectMany(s => new[] { s }.Concat(s.Pipelines.Values.SelectMany(Enabled)));

    /// <summary>Compares stage semantics, retaining unresolved source when semantics cannot be resolved.</summary>
    public static bool Equivalent(AggregationEditorStage first, AggregationEditorStage second, string collection)
    {
        if (Placeholders(first.Text).Count == 0 && Placeholders(second.Text).Count == 0)
            return Json(first, collection).Equals(Json(second, collection));
        if (first.Syntax != second.Syntax) return false;
        return first.Syntax == AggregationSyntax.Json ? JsonParts(first, collection) == JsonParts(second, collection)
            : first.Text.Trim() == second.Text.Trim();
    }

    /// <summary>Returns a JSON stage's operator and body without resolving template fragments.</summary>
    public static (string Operator, string Body) JsonParts(AggregationEditorStage stage, string collection)
    {
        if (Placeholders(stage.Text).Count == 0)
        {
            var element = Json(stage, collection).GetElement(0);
            return (element.Name, element.Value.ToJson(_json));
        }
        var source = Text(stage, AggregationSyntax.Json, collection).Trim();
        if (!source.StartsWith('{') || !source.EndsWith('}')) throw new ArgumentException("Expected a JSON stage object.");
        for (var i = 1; i < source.Length - 1; i++)
        {
            if (source[i] is '"' or '\'') { i = QuotedEnd(source, i); continue; }
            if (source.AsSpan(i).StartsWith("//")) { while (i < source.Length && source[i] != '\n') i++; continue; }
            if (source.AsSpan(i).StartsWith("/*"))
            {
                var end = source.IndexOf("*/", i + 2, StringComparison.Ordinal);
                if (end < 0) throw new ArgumentException("Unterminated comment.");
                i = end + 1;
                continue;
            }
            if (source[i] != ':') continue;
            var header = ParseJsonSource(source[..(i + 1)] + "null}");
            var operation = header.GetElement(0).Name;
            if (!operation.StartsWith('$')) throw new ArgumentException("Expected a MongoDB stage operator.");
            return (operation, source[(i + 1)..^1].Trim());
        }
        throw new ArgumentException("Expected a MongoDB stage operator and body.");
    }

    /// <summary>Finds unresolved tokens outside strings and ordinary comments.</summary>
    public static IReadOnlyList<string> Placeholders(string source)
        => AggregationTemplate.Names(source);

    private static IEnumerable<string> SplitJson(string text)
    {
        var start = text.IndexOf('[');
        if (start < 0 || !string.IsNullOrWhiteSpace(text[..start])) throw new ArgumentException("Expected a JSON pipeline array.");
        var depth = 0;
        var from = start + 1;
        for (var i = from; i < text.Length; i++)
        {
            if (text[i] is '"' or '\'') { i = QuotedEnd(text, i); continue; }
            if (text.AsSpan(i).StartsWith("//")) { while (i < text.Length && text[i] != '\n') i++; continue; }
            if (text.AsSpan(i).StartsWith("/*"))
            {
                var end = text.IndexOf("*/", i + 2, StringComparison.Ordinal);
                if (end < 0) throw new ArgumentException("Unterminated comment.");
                i = end + 1;
                continue;
            }
            if (text[i] == ']' && depth == 0)
            {
                var tail = text[from..i].Trim();
                if (tail.Length > 0) yield return tail;
                if (!string.IsNullOrWhiteSpace(text[(i + 1)..])) throw new ArgumentException("Unexpected text after pipeline.");
                yield break;
            }
            if (text[i] is '{' or '[') depth++;
            if (text[i] is '}' or ']') depth--;
            if (depth < 0) throw new ArgumentException("Unbalanced JSON template.");
            if (text[i] == ',' && depth == 0) { yield return text[from..i].Trim(); from = i + 1; }
        }
        throw new ArgumentException("Unterminated pipeline array.");
    }

    private static int QuotedEnd(string s, int start)
    {
        for (var i = start + 1; i < s.Length; i++)
        {
            if (s[i] == '\\') { i++; continue; }
            if (s[i] == s[start]) return i;
        }
        throw new ArgumentException("Unterminated string.");
    }
    private static BsonDocument ParseJsonSource(string source)
    {
        char[]? clean = null;
        for (var i = 0; i < source.Length; i++)
        {
            if (source[i] is '"' or '\'') { i = QuotedEnd(source, i); continue; }
            var end = i;
            if (source.AsSpan(i).StartsWith("//"))
                while (end < source.Length && source[end] is not ('\r' or '\n')) end++;
            else if (source.AsSpan(i).StartsWith("/*"))
            {
                var close = source.IndexOf("*/", i + 2, StringComparison.Ordinal);
                if (close < 0) throw new ArgumentException("Unterminated comment.");
                end = close + 2;
            }
            if (end == i) continue;
            clean ??= source.ToCharArray();
            for (var j = i; j < end; j++) if (source[j] is not ('\r' or '\n')) clean[j] = ' ';
            i = end - 1;
        }
        return BsonDocument.Parse(clean == null ? source : new string(clean));
    }
    private static string Escape(string s) => s.Replace("~", "~0").Replace("/", "~1");
    private static string Unescape(string s) => s.Replace("~1", "/").Replace("~0", "~");
}
