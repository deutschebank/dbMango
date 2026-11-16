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
using System.Globalization;
using Parser = Rms.Risk.Mango.Language.MongoAggregationForHumansParser;

namespace Rms.Risk.Mango.Language.Parsers;

public partial class MongoGrammarListener
{
    private static string Field(string text) => text.Trim('\'').TrimStart('$');
    private static string Text(string text) => JsonSerializer.Deserialize<string>(text)!;
    private static JsonNode? Expression(Parser.ExpressionContext context)
    {
        var expression = ListenerHelper.BuildAst(context);
        expression.SetProperty(AstExpressionFunctionCall.WithinFunctionProperty, true);
        return expression.AsJson();
    }

    private static JsonArray Fields(Parser.Var_listContext context) => new(
        ListenerHelper.BuildVarList(context).Cast<AstLetExpression>()
            .Select(field => (JsonNode?)JsonValue.Create(((AstExpressionVariable)field.Expression).Name)).ToArray());

    private static JsonObject Sort(Parser.Sort_var_listContext context)
    {
        var result = new JsonObject();
        void Add(Parser.Sort_var_listContext node)
        {
            if (node.identifier() != null)
                result.Add(Field(node.identifier().GetText()), node.DESC() != null ? -1 : 1);
            foreach (var child in node.sort_var_list()) Add(child);
        }
        Add(context);
        return result;
    }

    private void Structured(string name, JsonNode body) => _currentPipeline.Add(new AstStageStructured(name, body));

    private JsonArray FinishNestedPipeline()
    {
        var body = _currentPipeline.AsJson()!.AsArray();
        _currentPipeline = _pipelines.Pop();
        return body;
    }

    /// <inheritdoc />
    public override void ExitUnion_def(Parser.Union_defContext context)
    {
        if (context.STRING() == null && context.pipeline_def() == null)
            throw new ArgumentException("UNION WITH requires a collection or pipeline.");
        if (context.pipeline_def() == null)
            Structured("$unionWith", JsonValue.Create(Text(context.STRING().GetText()))!);
        else
        {
            var body = new JsonObject();
            if (context.STRING() != null) body["coll"] = Text(context.STRING().GetText());
            body["pipeline"] = FinishNestedPipeline();
            Structured("$unionWith", body);
        }
    }

    /// <inheritdoc />
    public override void ExitGraph_def(Parser.Graph_defContext context)
    {
        var body = new JsonObject
        {
            ["from"] = Text(context.STRING().GetText()),
            ["as"] = Field(context.name.GetText()),
            ["startWith"] = Expression(context.expression()),
            ["connectFromField"] = Field(context.fromField.GetText()),
            ["connectToField"] = Field(context.toField.GetText())
        };
        if (context.NUMBER() != null) body["maxDepth"] = JsonNode.Parse(context.NUMBER().GetText());
        if (context.depthField != null) body["depthField"] = Field(context.depthField.GetText());
        if (context.json() != null) body["restrictSearchWithMatch"] = JsonListenerHelper.Convert(context.json());
        Structured("$graphLookup", body);
    }

    /// <inheritdoc />
    public override void ExitGeo_def(Parser.Geo_defContext context)
    {
        var body = new JsonObject { ["near"] = JsonListenerHelper.Convert(context.near) };
        if (context.distance != null) body["distanceField"] = Field(context.distance.GetText());
        if (context.key != null) body["key"] = Field(context.key.GetText());
        if (context.minimum != null) body["minDistance"] = JsonNode.Parse(context.minimum.Text);
        if (context.maximum != null) body["maxDistance"] = JsonNode.Parse(context.maximum.Text);
        if (context.spherical != null) body["spherical"] = context.spherical.GetText() == "true";
        if (context.query != null) body["query"] = JsonListenerHelper.Convert(context.query);
        Structured("$geoNear", body);
    }

    /// <inheritdoc />
    public override void ExitDensify_def(Parser.Densify_defContext context)
    {
        var range = new JsonObject { ["step"] = JsonNode.Parse(context.NUMBER().GetText()) };
        if (context.STRING() != null) range["unit"] = Text(context.STRING().GetText());
        range["bounds"] = context.expression_array() == null
            ? JsonValue.Create(context.Stop.Text.ToLowerInvariant())
            : ListenerHelper.BuildArray(context.expression_array()).AsJson();
        var body = new JsonObject { ["field"] = Field(context.identifier().GetText()), ["range"] = range };
        if (context.var_list() != null) body["partitionByFields"] = Fields(context.var_list());
        Structured("$densify", body);
    }

    /// <inheritdoc />
    public override void ExitFill_def(Parser.Fill_defContext context)
    {
        var body = new JsonObject();
        if (context.expression() != null) body["partitionBy"] = Expression(context.expression());
        if (context.var_list() != null) body["partitionByFields"] = Fields(context.var_list());
        if (context.sort_var_list() != null) body["sortBy"] = Sort(context.sort_var_list());
        var output = new JsonObject();
        foreach (var assignment in context.fill_assignment())
            output.Add(Field(assignment.identifier().GetText()), assignment.method == null
                ? new JsonObject { ["value"] = Expression(assignment.expression()) }
                : new JsonObject { ["method"] = assignment.method.Text.ToLowerInvariant() });
        body["output"] = output;
        Structured("$fill", body);
    }

    /// <inheritdoc />
    public override void ExitWindow_def(Parser.Window_defContext context)
    {
        var body = new JsonObject();
        if (context.expression() != null) body["partitionBy"] = Expression(context.expression());
        if (context.sort_var_list() != null) body["sortBy"] = Sort(context.sort_var_list());
        var output = new JsonObject();
        foreach (var assignment in context.window_assignment())
        {
            var expression = Expression(assignment.expression()) as JsonObject
                ?? throw new ArgumentException("A window output requires an operator expression.");
            if (assignment.window_frame() is { } frame)
            {
                var bounds = new JsonArray();
                foreach (var bound in frame.window_bound())
                {
                    var text = bound.GetText();
                    bounds.Add(text is "CURRENT" or "UNBOUNDED"
                        ? JsonValue.Create(text.ToLowerInvariant()) : JsonNode.Parse(text.TrimStart('+')));
                }
                var window = new JsonObject { [frame.frameKind.Text.ToLowerInvariant()] = bounds };
                if (frame.STRING() != null) window["unit"] = Text(frame.STRING().GetText());
                expression["window"] = window;
            }
            output.Add(Field(assignment.identifier().GetText()), expression);
        }
        body["output"] = output;
        Structured("$setWindowFields", body);
    }

    /// <inheritdoc />
    public override void ExitDocuments_def(Parser.Documents_defContext context) =>
        Structured("$documents", context.json() != null
            ? JsonListenerHelper.Convert(context.json()) : Expression(context.expression())
                ?? throw new ArgumentException("DOCUMENTS cannot be null."));

    private static JsonNode Target(Parser.Target_defContext context) => context.database == null
        ? JsonValue.Create(Text(context.STRING(0).GetText()))!
        : new JsonObject { ["db"] = Text(context.database.Text), ["coll"] = Text(context.collection.Text) };

    /// <inheritdoc />
    public override void ExitOut_def(Parser.Out_defContext context)
    {
        var target = Target(context.target_def());
        if (context.json() != null)
        {
            if (target is not JsonObject targetObject)
                throw new ArgumentException("TIMESERIES requires an explicit database and collection.");
            targetObject["timeseries"] = JsonListenerHelper.Convert(context.json());
        }
        Structured("$out", target);
    }

    /// <inheritdoc />
    public override void ExitMerge_def(Parser.Merge_defContext context)
    {
        var body = new JsonObject { ["into"] = Target(context.target_def()) };
        if (context.var_list() != null) body["on"] = Fields(context.var_list());
        if (context.onName != null) body["on"] = Text(context.onName.Text);
        if (context.let_list() != null)
        {
            var variables = new JsonObject();
            foreach (var field in ListenerHelper.BuildLet(context.let_list())) field.AddToJson(variables);
            body["let"] = variables;
        }
        if (context.matched_action() is { } matched)
            body["whenMatched"] = matched.pipeline_def() != null ? FinishNestedPipeline()
                : JsonValue.Create(matched.GetText() == "KEEPEXISTING" ? "keepExisting" : matched.GetText().ToLowerInvariant());
        if (context.notMatched != null) body["whenNotMatched"] = context.notMatched.Text.ToLowerInvariant();
        Structured("$merge", body);
    }
}
