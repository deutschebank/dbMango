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

/// <summary>Represents a supported structured MongoDB stage and its validated JSON body.</summary>
public sealed class AstStageStructured : AstStage
{
    /// <inheritdoc />
    protected override bool RejectOptionCollisions => true;

    internal static bool CanRepresent(string name, JsonNode? body)
    {
        if (name == "$merge" && body is not JsonObject) return false;
        if (name == "$out" && body is JsonObject target && (!target.ContainsKey("db") || !target.ContainsKey("coll"))) return false;
        if (body is not JsonObject obj) return true;
        if (name == "$densify" && obj["range"] is JsonObject range &&
            range.Any(pair => pair.Key is not ("step" or "unit" or "bounds"))) return false;
        if (name == "$densify" && obj["range"]?["bounds"] is JsonValue bounds &&
            bounds.TryGetValue<string>(out var mode) && mode is not ("full" or "partition")) return false;
        if (name == "$merge" && obj["into"] is JsonObject into &&
            (into.Count != 2 || !into.ContainsKey("db") || !into.ContainsKey("coll"))) return false;
        if (name is "$fill" or "$setWindowFields")
        {
            if (obj["sortBy"] is JsonObject sort && sort.Any(pair =>
                pair.Value is not JsonValue v || !v.TryGetValue<int>(out var order) || order is not (1 or -1))) return false;
            if (obj["output"] is not JsonObject output) return true;
            foreach (var value in output.Select(pair => pair.Value))
            {
                if (value is not JsonObject entry) continue;
                if (name == "$fill" && (entry.Count != 1 || !entry.ContainsKey("value") &&
                    entry["method"]?.GetValue<string>() is not ("linear" or "locf"))) return false;
                if (name == "$setWindowFields" && entry["window"] is JsonObject frame &&
                    frame.Any(pair => pair.Key is not ("documents" or "range" or "unit"))) return false;
            }
        }
        return true;
    }

    /// <summary>Gets the supported MongoDB stage names.</summary>
    public static IReadOnlySet<string> StageNames { get; } = new HashSet<string>
    {
        "$unionWith", "$graphLookup", "$geoNear", "$densify", "$fill",
        "$setWindowFields", "$documents", "$out", "$merge"
    };

    private readonly JsonNode _body;
    /// <summary>Gets the MongoDB stage name.</summary>
    public string StageName { get; }
    /// <summary>Gets a copy of the validated stage body.</summary>
    public JsonNode Body => _body.DeepClone();

    /// <summary>Creates a structured stage from a supported name and JSON body.</summary>
    public AstStageStructured(string stageName, JsonNode body)
    {
        if (!StageNames.Contains(stageName))
            throw new ArgumentException($"Unknown structured stage {stageName}.", nameof(stageName));
        StageName = stageName;
        _body = body.DeepClone();
        Validate();
    }

    private void Validate()
    {
        if (StageName == "$documents") return;
        if (StageName is "$out" or "$unionWith" && _body is JsonValue scalar && scalar.TryGetValue<string>(out _)) return;
        if (_body is not JsonObject body) throw new ArgumentException($"{StageName} requires an object.");
        var required = StageName switch
        {
            "$graphLookup" => new[] { "from", "as", "startWith", "connectFromField", "connectToField" },
            "$geoNear" => ["near"],
            "$densify" => ["field", "range"],
            "$fill" or "$setWindowFields" => ["output"],
            "$merge" => ["into"],
            "$out" => ["db", "coll"],
            _ => Array.Empty<string>()
        };
        foreach (var key in required)
            if (!body.ContainsKey(key)) throw new ArgumentException($"{StageName} requires {key}.");
        if (StageName == "$unionWith" && !body.ContainsKey("coll") && !body.ContainsKey("pipeline"))
            throw new ArgumentException("$unionWith requires coll or pipeline.");
        if (StageName == "$fill" && body.ContainsKey("partitionBy") && body.ContainsKey("partitionByFields"))
            throw new ArgumentException("$fill partitionBy and partitionByFields are mutually exclusive.");
        if (StageName == "$densify")
        {
            if (body["range"] is not JsonObject range || range["step"] is not JsonValue step ||
                !double.TryParse(step.ToJsonString(), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var number) || number <= 0 ||
                !range.ContainsKey("bounds"))
                throw new ArgumentException("DENSIFY requires a positive step and bounds.");
            if (range["bounds"] is JsonArray explicitBounds && explicitBounds.Count != 2)
                throw new ArgumentException("DENSIFY bounds require exactly two values.");
        }
        if (StageName is "$fill" or "$setWindowFields")
        {
            if (body["output"] is not JsonObject { Count: > 0 } output)
                throw new ArgumentException($"{StageName} requires nonempty output.");
            foreach (var (name, value) in output)
            {
                if (value is not JsonObject entry)
                    throw new ArgumentException($"{StageName} output '{name}' requires an object.");
                if (StageName == "$fill") continue;
                if (entry.Count(pair => pair.Key != "window") != 1 ||
                    !entry.Any(pair => pair.Key.StartsWith('$')))
                    throw new ArgumentException($"WINDOW output '{name}' requires exactly one operator.");
                if (!entry.ContainsKey("window")) continue;
                if (entry["window"] is not JsonObject frame ||
                    frame.ContainsKey("documents") == frame.ContainsKey("range"))
                    throw new ArgumentException("A window frame requires exactly one of documents or range.");
                var frameKind = frame.ContainsKey("documents") ? "documents" : "range";
                if (frame[frameKind] is not JsonArray { Count: 2 } frameBounds)
                    throw new ArgumentException("A window frame requires exactly two bounds.");
                if (frameKind == "documents" && frame.ContainsKey("unit"))
                    throw new ArgumentException("Window units apply only to RANGE frames.");
                foreach (var bound in frameBounds)
                {
                    if (bound is not JsonValue literal ||
                        !(literal.TryGetValue<string>(out var text) && text is "current" or "unbounded" ||
                          literal.GetValueKind() == JsonValueKind.Number &&
                          (frameKind == "range" || long.TryParse(literal.ToJsonString(), out _))))
                        throw new ArgumentException("Window bounds must be numeric, CURRENT or UNBOUNDED.");
                }
            }
        }
    }

    /// <inheritdoc />
    public override JsonNode? AsJson() => ApplyOptions(new JsonObject { [StageName] = _body.DeepClone() });

    /// <inheritdoc />
    public override void Append(StringBuilder sb, int indent)
    {
        sb.Append(Spaces(indent));
        var body = _body.DeepClone();
        JsonNode? Take(string key)
        {
            var obj = body.AsObject();
            if (!obj.TryGetPropertyValue(key, out var value)) return null;
            obj.Remove(key);
            return value;
        }
        bool Has(string key) => body is JsonObject obj && obj.ContainsKey(key);
        string Str(JsonNode? value) => value?.GetValue<string>() ?? throw new ArgumentException($"{StageName} requires a string.");
        string Field(JsonNode? value)
        {
            var text = new StringBuilder();
            AppendField(text, Str(value));
            return text.ToString();
        }
        string Expr(JsonNode? value) => Parsers.AggregationPipelineParser.ParseExpression(value).AsText();
        string FieldList(JsonNode? value) => string.Join(", ", value!.AsArray().Select(Field));
        string Sort(JsonNode? value) => string.Join(", ", value!.AsObject().Select(pair =>
            $"{Field(JsonValue.Create(pair.Key))} {(pair.Value!.GetValue<int>() == -1 ? "DESC" : "ASC")}"));
        string Target(JsonNode value) => value is JsonValue
            ? JsonSerializer.Serialize(Str(value))
            : $"DATABASE {JsonSerializer.Serialize(Str(value["db"]))} COLLECTION {JsonSerializer.Serialize(Str(value["coll"]))}";
        void Clause(string key, string keyword, Func<JsonNode?, string> format)
        {
            if (Has(key)) sb.Append($" {(keyword.Length == 0 ? "" : keyword + " ")}{format(Take(key))}");
        }
        void Pipeline(JsonNode? value)
        {
            sb.AppendLine(" PIPELINE {");
            Parsers.AggregationPipelineParser.Parse("", value!.AsArray()).Pipeline!.Append(sb, indent + 1);
            sb.Append($"{Spaces(indent)}}}");
        }

        switch (StageName)
        {
            case "$documents":
                sb.Append($"DOCUMENTS {(body is JsonArray ? body.ToJsonString() : Expr(body))}");
                break;
            case "$unionWith":
                sb.Append("UNION WITH");
                if (body is JsonValue) sb.Append($" {JsonSerializer.Serialize(Str(body))}");
                else
                {
                    Clause("coll", "", value => JsonSerializer.Serialize(Str(value)));
                    if (Has("pipeline")) Pipeline(Take("pipeline"));
                }
                break;
            case "$graphLookup":
                sb.Append($"GRAPH JOIN {JsonSerializer.Serialize(Str(Take("from")))} AS {Field(Take("as"))}");
                sb.Append($" START WITH {Expr(Take("startWith"))} CONNECT {Field(Take("connectFromField"))} TO {Field(Take("connectToField"))}");
                Clause("maxDepth", "MAX DEPTH", value => value!.ToJsonString());
                Clause("depthField", "DEPTH AS", Field);
                Clause("restrictSearchWithMatch", "RESTRICT", value => value!.ToJsonString());
                break;
            case "$geoNear":
                sb.Append($"GEO NEAR {Take("near")!.ToJsonString()}");
                Clause("distanceField", "DISTANCE AS", Field);
                Clause("key", "KEY", Field);
                Clause("minDistance", "MIN", value => value!.ToJsonString());
                Clause("maxDistance", "MAX", value => value!.ToJsonString());
                Clause("spherical", "SPHERICAL", value => value!.ToJsonString());
                Clause("query", "QUERY", value => value!.ToJsonString());
                break;
            case "$densify":
                sb.Append($"DENSIFY {Field(Take("field"))}");
                Clause("partitionByFields", "PARTITION BY", FieldList);
                var range = Take("range")!.AsObject();
                sb.Append($" STEP {range["step"]!.ToJsonString()}");
                if (range.ContainsKey("unit")) sb.Append($" UNIT {range["unit"]!.ToJsonString()}");
                var bounds = range["bounds"]!;
                sb.Append($" BOUNDS {(bounds is JsonArray ? $"[{string.Join(", ", bounds.AsArray().Select(Expr))}]" : Str(bounds).ToUpperInvariant())}");
                break;
            case "$fill":
            case "$setWindowFields":
                var fill = StageName == "$fill";
                sb.Append(fill ? "FILL" : "WINDOW");
                Clause("partitionBy", "PARTITION BY", Expr);
                Clause("partitionByFields", "PARTITION FIELDS", FieldList);
                Clause("sortBy", "SORT BY", Sort);
                sb.Append(" OUTPUT { ");
                var first = true;
                foreach (var (name, value) in Take("output")!.AsObject())
                {
                    if (!first) sb.Append(", ");
                    first = false;
                    var output = value!.DeepClone().AsObject();
                    if (fill)
                        sb.Append(output.ContainsKey("method") ? $"METHOD {Str(output["method"]).ToUpperInvariant()}" : $"VALUE {Expr(output["value"])}");
                    else
                    {
                        output.Remove("window");
                        sb.Append(Expr(output));
                    }
                    sb.Append($" AS {Field(JsonValue.Create(name))}");
                    if (!fill && value["window"] is JsonObject frame)
                    {
                        var frameKind = frame.ContainsKey("documents") ? "documents" : "range";
                        string Bound(JsonNode? bound) => bound is JsonValue v && v.TryGetValue<string>(out var text)
                            ? text.ToUpperInvariant() : bound!.ToJsonString();
                        sb.Append($" OVER {frameKind.ToUpperInvariant()} [{string.Join(", ", frame[frameKind]!.AsArray().Select(Bound))}]");
                        if (frame.ContainsKey("unit")) sb.Append($" UNIT {frame["unit"]!.ToJsonString()}");
                    }
                }
                sb.Append(" }");
                break;
            case "$out":
                sb.Append($"OUT TO {Target(body)}");
                if (body is JsonObject outBody)
                {
                    outBody.Remove("db"); outBody.Remove("coll");
                    Clause("timeseries", "TIMESERIES", value => value!.ToJsonString());
                }
                break;
            case "$merge":
                sb.Append($"MERGE INTO {Target(Take("into")!)}");
                Clause("on", "ON", value => value is JsonArray ? FieldList(value) : value!.ToJsonString());
                if (Has("let"))
                {
                    var variables = Take("let")!.AsObject();
                    sb.Append($" LET {string.Join(", ", variables.Select(pair => $"{Expr(pair.Value)} AS {Field(JsonValue.Create(pair.Key))}"))}");
                }
                if (Has("whenMatched"))
                {
                    var action = Take("whenMatched");
                    sb.Append(" WHEN MATCHED");
                    if (action is JsonArray) Pipeline(action);
                    else sb.Append($" {(Str(action) == "keepExisting" ? "KEEP EXISTING" : Str(action).ToUpperInvariant())}");
                }
                Clause("whenNotMatched", "WHEN NOT MATCHED", value => Str(value).ToUpperInvariant());
                break;
        }
        if (body is JsonObject { Count: > 0 } extras && StageName != "$documents")
            sb.Append($" OPTIONS {extras.ToJsonString()}");
        AppendOptions(sb);
        sb.AppendLine();
    }
}
