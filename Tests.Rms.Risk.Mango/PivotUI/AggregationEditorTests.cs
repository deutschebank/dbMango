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
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Reflection;
using Blazored.Modal;
using Blazored.Modal.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using Moq;
using Rms.Risk.Mango.Language;
using Rms.Risk.Mango.Language.AfhEditorAnalysis;
using Rms.Risk.Mango.Language.Ast;
using Rms.Risk.Mango.Pivot.Core;
using Rms.Risk.Mango.Pivot.Core.Models;
using Rms.Risk.Mango.Pivot.Core.MongoDb;
using Rms.Risk.Mango.Pivot.UI.AggregationEditor;
using Rms.Risk.Mango.Pivot.UI.Controls;
using Rms.Risk.Mango.Pivot.UI.Forms;
using Rms.Risk.Mango.Pivot.UI.Pivot;

namespace Tests.Rms.Risk.Mango.PivotUI;

[TestFixture]
internal class AggregationEditorTests
{
    internal const string RhoPivotTemplate = """
        [
          {"$match":{"$and":[ [EXTRA_FILTER] ]}},
          {"$project":{
            "RhoDetails.OpeningRho":"$RhoDetails.OpeningRho",
            "RhoDetails.ClosingRho":"$RhoDetails.ClosingRho",
            "RhoDetails.RhoImpact":"$RhoDetails.RhoImpact",
            "RhoDetails.Rho2ndOrderImpact":"$RhoDetails.Rho2ndOrderImpact",
            "CurvePrefix":{"$concat":[
              {"$dateToString":{"format":"%Y%m%d","date":"$COB"}},"-",
              {"$toString":"$OpeningYcRateSetId"},"-",{"$toString":"$ClosingYcRateSetId"},"-","$Layer","-YC-",
            ]},
            [KEYS]
          }},
          {"$match":{
            // select non-empty RhoImpact
            "$or":[{"RhoDetails.RhoImpact":{"$gt":{}}},{"RhoDetails.Rho2NdOrderImpact":{"$gt":{}}}]
          }},
          {"$project":{"CurvePrefix":1,"Data":{"$objectToArray":"$RhoDetails"},[KEYS]}},
          {"$unwind":{"path":"$Data"}},
          {"$project":{"CurvePrefix":1,"Type":"$Data.k","Data":{"$objectToArray":"$Data.v"},[KEYS]}},
          {"$unwind":{"path":"$Data"}},
          {"$project":{
            "CurvePrefix":{"$concat":["$CurvePrefix","$Data.k","-"]},"Type":1,"Ccy":"$Data.v.Ccy",
            "Curve":{"$ifNull":["$Data.v.Curve","$Data.v.CurveName","$Data.v.CurveType"]},
            "FundingName":"$Data.v.FundingName","Data":{"$objectToArray":"$Data.v.Data"},[KEYS]
          }},
          {"$unwind":{"path":"$Data","includeArrayIndex":"Order"}},
          {"$project":{
            "CurveKey":{"$concat":["$CurvePrefix","$Data.k"]},"Ccy":1,"Curve":1,"FundingName":1,
            "Tenor":"$Data.k","Order":1,"Data":[{"Type":"$Type","Value":"$Data.v"}],[KEYS]
          }},
          {"$project":{
            "CurveKey":1,"Ccy":1,"Curve":1,"FundingName":1,"Tenor":1,"Order":1,
            "Value":{"$arrayToObject":{"$map":{"input":"$Data","as":"d","in":["$$d.Type","$$d.Value"]}}},[KEYS]
          }},
          {"$group":{
            "_id":{"CurveKey":"$CurveKey","Ccy":"$Ccy","Curve":"$Curve","FundingName":"$FundingName","Tenor":"$Tenor",[KEYS]},
            "Order":{"$max":"$Order"},"OpeningRho":{"$sum":"$Value.OpeningRho"},"ClosingRho":{"$sum":"$Value.ClosingRho"},
            "RhoImpact":{"$sum":"$Value.RhoImpact"},"Rho2ndOrderImpact":{"$sum":"$Value.Rho2ndOrderImpact"}
          }},
          {"$match":{"$or":[
            {"RhoImpact":{"$gt":1E-08}},{"RhoImpact":{"$lt":-1E-08}},
            {"Rho2NdOrderImpact":{"$gt":1E-08}},{"Rho2NdOrderImpact":{"$lt":-1E-08}}
          ]}},
          {"$lookup":{"from":"PnL-Market","localField":"_id.CurveKey","foreignField":"_id","as":"Market"}},
          {"$unwind":{"path":"$Market"}},
          {"$project":{
            "Order":"$Order","OpeningCurve":"$Market.Opening","ClosingCurve":"$Market.Closing","CurveMove":"$Market.Move",
            "OpeningRho":"$OpeningRho","ClosingRho":"$ClosingRho","RhoMove":{"$subtract":["$ClosingRho","$OpeningRho"]},
            "RhoImpact":"$RhoImpact","Rho2ndOrderImpact":"$Rho2ndOrderImpact"
          }},
          {"$sort":{"_id.Ccy":1,"_id.Curve":1,"_id.FundingName":1,"Tenor":1,"Order":1}},
          {"$project":{
            "_id":{"Ccy":1,"Curve":1,"FundingName":1,"Tenor":1,[KEYS_PRESERVE]},
            "OpeningCurve":"$OpeningCurve","ClosingCurve":"$ClosingCurve","CurveMove":"$CurveMove",
            "OpeningRho":"$OpeningRho","ClosingRho":"$ClosingRho","RhoMove":"$RhoMove",
            "RhoImpact":"$RhoImpact","Rho2ndOrderImpact":"$Rho2ndOrderImpact"
          }}
        ]
        """;

    [Test]
    public async Task SavedJsonPivotOpensDirectlyAsVisualStagesWithoutChangingItsTemplate()
    {
        var activator = new CapturingActivator();
        await using var services = Services(activator);
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<AggregationEditorDialog>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Text"] = RhoPivotTemplate, ["Syntax"] = AggregationSyntax.Json, ["Collection"] = "trades"
            }));
            var html = root.ToHtmlString();
            Assert.That(html, Does.Not.Contain("Out of sync:").And.Not.Contain("id=\"ae-dialog-text\""));
            Assert.That(System.Text.RegularExpressions.Regex.Matches(html, "data-ae-stage=").Count, Is.EqualTo(18));
            Assert.That(html, Does.Contain("Text Editor</button>"));
            Assert.That(html, Does.Contain("[EXTRA_FILTER]").And.Not.Contain("/*[EXTRA_FILTER]*/"));
            Assert.That(html, Does.Not.Contain("conversion unavailable:"));
            var cards = System.Text.RegularExpressions.Regex.Matches(html, "<pre class=\"ae-stage-source\"[^>]*>(.*?)</pre>",
                System.Text.RegularExpressions.RegexOptions.Singleline);
            Assert.That(cards.Count, Is.EqualTo(17), "The selected stage uses the highlighted editor instead of a readonly card source.");
            Assert.That(System.Net.WebUtility.HtmlDecode(cards[4].Groups[1].Value).TrimStart(), Does.StartWith("PROJECT").And.Contain("[KEYS]").And.Not.Contain("JSON [KEYS]"));
            Assert.That(System.Net.WebUtility.HtmlDecode(cards[10].Groups[1].Value).TrimStart(), Does.StartWith("GROUP BY").And.Contain("[KEYS]"));
            Assert.That(System.Net.WebUtility.HtmlDecode(cards[16].Groups[1].Value).TrimStart(), Does.StartWith("PROJECT ID").And.Contain("[KEYS_PRESERVE]"));
            var dialog = activator.Components.OfType<AggregationEditorDialog>().Single();
            var draft = (AggregationEditorState)typeof(AggregationEditorDialog).GetField("_draft", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(dialog)!;
            var exported = AggregationDocument.Export(draft, AggregationSyntax.Json);
            Assert.That(exported, Does.Contain("// select non-empty RhoImpact").And.Contain("[KEYS]").And.Contain("[KEYS_PRESERVE]").And.Contain("[EXTRA_FILTER]"));
            Assert.That(draft.Syntax, Is.EqualTo(AggregationSyntax.Json));
        });
    }

    [Test]
    public void JsonCommentsDoNotAlterQuotedTextOrMongoBsonTypes()
    {
        const string text = """
            [{"$project":{
              // braces, arrays and tokens in a comment: { [UNUSED] }
              "url":{"$literal":"https://host/path/*keep*/"},
              "quoted":{"$literal":"quote: \" // keep"},
              "identifier":{"$literal":ObjectId("507f1f77bcf86cd799439011")},
              "large":{"$literal":NumberLong("9007199254740993")},
              /* block comment */ "items":{"$literal":[1,2,]}
            }}]
            """;
        var state = AggregationDocument.Read(text, AggregationSyntax.Json, "trades");
        var project = AggregationDocument.Json(state.Stages[0], "trades")["$project"];
        Assert.That(project["url"]["$literal"].AsString, Is.EqualTo("https://host/path/*keep*/"));
        Assert.That(project["quoted"]["$literal"].AsString, Is.EqualTo("quote: \" // keep"));
        Assert.That(project["identifier"]["$literal"].BsonType, Is.EqualTo(BsonType.ObjectId));
        Assert.That(project["large"]["$literal"].AsInt64, Is.EqualTo(9007199254740993L));
        Assert.That(project["items"]["$literal"].AsBsonArray, Has.Count.EqualTo(2));
        Assert.That(AggregationDocument.Export(state, AggregationSyntax.Json), Does.Contain("/* block comment */"));
    }

    [Test]
    public async Task ImportErrorsStayInVisualDialogAndPreserveSourceForExplicitRepair()
    {
        const string invalid = "[not a valid stage]";
        var activator = new CapturingActivator();
        await using var services = Services(activator);
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<AggregationEditorDialog>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Text"] = invalid, ["Syntax"] = AggregationSyntax.Json, ["Collection"] = "trades"
            }));
            Assert.That(root.ToHtmlString(), Does.Contain("Cannot import query:").And.Contain("Text Editor</button>").And.Not.Contain("ae-dialog-code"));
            var dialog = activator.Components.OfType<AggregationEditorDialog>().Single();
            await Invoke(dialog, "Apply");
            Assert.That(typeof(AggregationEditorDialog).GetField("_text", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(dialog), Is.EqualTo(invalid));
            await Invoke(dialog, "Switch");
            await dialog.SetParametersAsync(ParameterView.Empty);
            Assert.That(root.ToHtmlString(), Does.Contain("ae-dialog-code").And.Contain(invalid));
            var textEditor = activator.Components.OfType<FormCodeEditor>().Last();
            Assert.That(textEditor.MediaType, Is.EqualTo("application/json"));
            await textEditor.UpdateScriptField("""[{"$limit":3}]""");
            await Invoke(dialog, "Switch");
            await dialog.SetParametersAsync(ParameterView.Empty);
            Assert.That(root.ToHtmlString(), Does.Contain("data-ae-stage=").And.Not.Contain("ae-dialog-code"));
        });
    }

    [Test]
    public void AfhSourceRetainsCommentsAndStageBoundaries()
    {
        const string text = "FROM \"trades\" PIPELINE {\nWHERE active == true /* keep this */\nGROUP BY Desk, Book LET sum(amount) AS Total\nSORT BY Total DESC\n}";
        var state = AggregationDocument.Read(text, AggregationSyntax.Afh, "");
        Assert.That(state.Stages, Has.Count.EqualTo(3));
        Assert.That(state.Stages[0].Text, Does.Contain("/* keep this */"));
        var json = AggregationDocument.Export(state, AggregationSyntax.Json);
        Assert.That(BsonSerializer.Deserialize<BsonArray>(json), Has.Count.EqualTo(3));
    }

    [Test]
    public void AfhPlaceholdersSurviveStageMovesAndExport()
    {
        const string source = "FROM \"trades\" PIPELINE { WHERE active == true /*[EXTRA_FILTER]*/ GROUP BY /*[KEYS]*/ LET sum(amount) AS Total SORT BY Total DESC }";
        var state = AggregationDocument.Read(source, AggregationSyntax.Afh, "trades");
        Assert.That(state.Stages, Has.Count.EqualTo(3));
        Assert.That(AggregationDocument.Export(state, AggregationSyntax.Afh), Does.Contain("/*[KEYS]*/"));
        Assert.That(AggregationDocument.Export(state, AggregationSyntax.Afh), Does.Contain("/*[EXTRA_FILTER]*/"));
    }

    [Test]
    public void JsonTemplatesDistinguishTokensFromStringsAndArrays()
    {
        const string source = """[{"$match":{[EXTRA_FILTER]}},{"$group":{"_id":{[KEYS]},"text":{"$first":"[NOT_A_TOKEN]"},"v":{"$first":[1,2]}}}]""";
        var state = AggregationDocument.Read(source, AggregationSyntax.Json, "trades");
        Assert.That(state.Stages, Has.Count.EqualTo(2));
        Assert.That(AggregationDocument.Placeholders(source), Is.EquivalentTo(new[] { "EXTRA_FILTER", "KEYS" }));
        Assert.That(AggregationDocument.Export(state, AggregationSyntax.Json), Does.Contain("[KEYS]"));
        var parts = AggregationDocument.JsonParts(state.Stages[1], "trades");
        Assert.That(parts.Operator, Is.EqualTo("$group"));
        Assert.That(parts.Body, Does.Contain("[KEYS]"));
    }

    [TestCase("""{"$match":{"$and":[[EXTRA_FILTER]]}}""")]
    [TestCase("""{"$match":{"active":true,"$and":[[EXTRA_FILTER],{"Desk":"FX"}]}}""")]
    [TestCase("""{"$match":{"$or":[{"Desk":"FX"},{"Desk":"Rates"}],"$and":[[EXTRA_FILTER]]}}""")]
    [TestCase("""{"$match":{"$or":[[EXTRA_FILTER],{"active":true}]}}""")]
    [TestCase("""{"$match":{"$or":[{"$and":[{"a":1},[EXTRA_FILTER]]},[EXTRA_FILTER]]}}""")]
    [TestCase("""{"$match":[EXTRA_FILTER]}""")]
    [TestCase("""{"$match":{[EXTRA_FILTER]}}""")]
    [TestCase("""{"$match":{"$and":[{"$or":[[EXTRA_FILTER],{"active":true,"Desk":"FX"}]},{"$or":[{"Desk":"Rates"},[EXTRA_FILTER]]}]}}""")]
    [TestCase("""{"$match":{"code":{"$regex":"^FX","$options":"i"},"$and":[[EXTRA_FILTER]]}}""")]
    [TestCase("""{"$match":{"note":"$Book","$and":[[EXTRA_FILTER]]}}""")]
    [TestCase("""{"$match":{"$expr":{"$gt":["$amount",10]},"$and":[[EXTRA_FILTER]]}}""")]
    public void ExtraFilterConvertsWithoutExpandingOrMovingTheSavedParameter(string source)
    {
        var stage = AggregationDocument.Create(source, AggregationSyntax.Json);
        var afh = AggregationDocument.Text(stage, AggregationSyntax.Afh, "trades");
        Assert.That(afh, Does.StartWith("WHERE").And.Contain("[EXTRA_FILTER]").And.Not.Contain("/*")
            .And.Not.Contain("\"$and\"").And.Not.Contain("\"$or\""));
        if (source == """{"$match":{"$and":[[EXTRA_FILTER]]}}""") Assert.That(afh, Is.EqualTo("WHERE [EXTRA_FILTER]"));
        Assert.That(stage.Text, Is.EqualTo(source));
        var converted = AggregationDocument.Create(afh, AggregationSyntax.Afh);
        var json = AggregationDocument.Text(converted, AggregationSyntax.Json, "trades");
        Assert.That(json, Does.Contain("[EXTRA_FILTER]"));
        foreach (var filter in new[] { "", """{"Book":"Rates"}""" })
        {
            var original = AggregationTemplate.Json(source);
            var originalNode = System.Text.Json.Nodes.JsonNode.Parse(AggregationDocument.Json(
                AggregationDocument.Create(original.ParsingSource, AggregationSyntax.Json), "trades").ToJson())!;
            var expected = original.Resolve(originalNode, _ => System.Text.Json.Nodes.JsonNode.Parse(filter.Length == 0 ? "{}" : filter)!);
            var roundTrip = AggregationTemplate.Json(json);
            var roundTripNode = System.Text.Json.Nodes.JsonNode.Parse(AggregationDocument.Json(
                AggregationDocument.Create(roundTrip.ParsingSource, AggregationSyntax.Json), "trades").ToJson())!;
            Assert.That(NormalizeMatches(BsonDocument.Parse(roundTrip.Resolve(roundTripNode,
                _ => System.Text.Json.Nodes.JsonNode.Parse(filter.Length == 0 ? "{}" : filter)!).ToJsonString())),
                Is.EqualTo(NormalizeMatches(BsonDocument.Parse(expected.ToJsonString()))));
        }
    }

    [Test]
    public void ExtraFilterConversionDoesNotMoveOrPredicatesOrMistakeQuotedTokens()
    {
        const string afh = """WHERE note == "[EXTRA_FILTER]" OR [EXTRA_FILTER]""";
        var json = AggregationDocument.Text(AggregationDocument.Create(afh, AggregationSyntax.Afh), AggregationSyntax.Json, "trades");
        var pivot = new PivotDefinition { Filter = """{"Book":"Rates"}""" };
        var match = BsonDocument.Parse(pivot.ResolveJsonQueryTemplate(json, null, []))["$match"];
        Assert.That(match["$or"][0]["note"].AsString, Is.EqualTo("[EXTRA_FILTER]"));
        Assert.That(match["$or"][1], Is.EqualTo(new BsonDocument("Book", "Rates")));
        Assert.That(AggregationDocument.Placeholders(json), Is.EqualTo(new[] { "EXTRA_FILTER" }));
    }

    [TestCase("WHERE { \"$and\": [[EXTRA_FILTER]] }")]
    [TestCase("WHERE JSON { \"$and\": [[EXTRA_FILTER]] }")]
    public void PreviouslyGeneratedJsonBodiedWhereTemplatesRenderNativePredicates(string source)
    {
        var stage = AggregationDocument.Create(source, AggregationSyntax.Afh);
        Assert.That(AggregationDocument.Text(stage, AggregationSyntax.Afh, "trades"), Is.EqualTo("WHERE [EXTRA_FILTER]"));
        Assert.That(stage.Text, Is.EqualTo(source));
    }

    [Test]
    public void NativePredicatesKeepAllStaticConditionsAndCoupledQueryOperators()
    {
        const string source = """{"$match":{"active":true,"amount":{"$gt":0,"$lt":10},"code":{"$regex":"^FX","$options":"i"},"$or":[{"Desk":"Rates"},{"Desk":"FX"}]}}""";
        var stage = AggregationDocument.Create(source, AggregationSyntax.Json);
        var afh = AggregationDocument.Text(stage, AggregationSyntax.Afh, "trades");
        Assert.That(afh, Does.StartWith("WHERE active == true").And.Contain("AND ").And.Contain("OR ")
            .And.Not.Contain("\"$and\"").And.Not.Contain("\"$or\""));
        Assert.That(NormalizeMatches(AggregationDocument.Json(AggregationDocument.Create(afh, AggregationSyntax.Afh), "trades")),
            Is.EqualTo(NormalizeMatches(BsonDocument.Parse(source))));
    }

    [Test]
    public void FormattingAfhTemplatesRestoresParametersInEveryStagePosition()
    {
        const string source = """
            FROM "PnL" PIPELINE {
              WHERE [EXTRA_FILTER]
              WHERE $VegaDetails.VegaImpact > JSON {}
              PROJECT HedgeLVSVInstruments,
                ($VegaDetails.OpeningVega) AS "VegaDetails.OpeningVega",
                ($VegaDetails.ClosingVega) AS "VegaDetails.ClosingVega",
                ($VegaDetails.VegaImpact) AS "VegaDetails.VegaImpact",
                ($VegaDetails.Vega2ndOrderImpact) AS "VegaDetails.Vega2ndOrderImpact",
                concat(dateToString(format: "%Y%m%d", date: COB), "-", toString(OpeningVolRateSetId),
                  "-", toString(ClosingVolRateSetId), "-", Layer, "-Vol-") AS CurvePrefix, [KEYS]
              PROJECT CurvePrefix, objectToArray(VegaDetails) AS VegaDetails, [KEYS]
              UNWIND VegaDetails
              PROJECT CurvePrefix, $VegaDetails.k AS Type, objectToArray($VegaDetails.v) AS Data, [KEYS]
              UNWIND Data
              WHERE Type == "OpeningVega" OR Type == "VegaImpact" OR Type == "Vega2ndOrderImpact"
              PROJECT concat(CurvePrefix, $Data.v.CcyPair, "-") AS CurvePrefix,
                Type, $Data.v.CcyPair AS CcyPair, objectToArray($Data.v.Data) AS Data, [KEYS]
              UNWIND Data INDEX Order
              PROJECT CurvePrefix, CcyPair, $Data.k AS Tenor, Order, Type, objectToArray($Data.v) AS Data, [KEYS]
              UNWIND Data
              PROJECT CurvePrefix, concat(CurvePrefix, Tenor, "-", $Data.k) AS CurveKey,
                CcyPair, Type, Tenor, Order, $Data.k AS Delta, $Data.v AS Value, [KEYS]
              WHERE Delta == "10RR" OR Delta == "10FLY" OR Delta == "25RR" OR Delta == "25FLY"
                OR Delta == "10C" OR Delta == "10P" OR Delta == "25C" OR Delta == "25P" OR Delta == "DN"
              GROUP BY CurvePrefix, CcyPair, Type, Tenor, Delta, CurveKey, [KEYS]
                LET max(Order) AS Order, sum(Value) AS Value
              JOIN "PnL-Market" AS Market ON $_id.CurveKey == _id
              UNWIND Market
              ADD Order AS "_id.Order", [
                { "OpeningCurve" AS "k", $Market.Opening AS "v" },
                { "CurveMove" AS "k", $Market.Move AS "v" },
                { "Value" AS "k", Value AS "v" }
              ] AS "_id.Data"
              REPLACE ROOT WITH _id
              UNWIND Data
              PROJECT CurvePrefix, CcyPair, Tenor, Order, Delta,
                cond(if: $Data.k == "OpeningCurve" OR $Data.k == "CurveMove", then: $Data.k, else: Type) AS Type,
                $Data.v AS Value, [KEYS]
              GROUP BY CurvePrefix, CcyPair, Tenor, [KEYS]
                LET max(Order) AS Order, addToSet(Name: concat(Delta, " ", Type), Value: Value) AS Items
              PROJECT _id, Order, arrayToObject(zip(inputs: [$Items.Name, $Items.Value])) AS tmp
              ADD _id AS "tmp._id", Order AS "tmp.Order"
              REPLACE ROOT WITH tmp
              WHERE 'DN OpeningVega' != null AND 'DN OpeningVega' != null
              REPLACE ID { $_id.CcyPair AS CcyPair, $_id.Tenor AS Tenor, [KEYS_FROM_ID_TO_ROOT] }
                Order, 'DN OpeningCurve', '10RR OpeningCurve', '25RR OpeningCurve',
                '10FLY OpeningCurve', '25FLY OpeningCurve', '25P OpeningCurve', '10P OpeningCurve',
                '10C OpeningCurve', '25C OpeningCurve', 'DN CurveMove', '10RR CurveMove', '25RR CurveMove',
                '10FLY CurveMove', '25FLY CurveMove', '25P CurveMove', '10P CurveMove', '10C CurveMove', '25C CurveMove',
                'DN OpeningVega', '10RR OpeningVega', '25RR OpeningVega', '10FLY OpeningVega', '25FLY OpeningVega',
                '25P OpeningVega', '10P OpeningVega', '10C OpeningVega', '25C OpeningVega',
                'DN VegaImpact', '10RR VegaImpact', '25RR VegaImpact', '10FLY VegaImpact', '25FLY VegaImpact',
                '25P VegaImpact', '10P VegaImpact', '10C VegaImpact', '25C VegaImpact',
                'DN Vega2ndOrderImpact', '10RR Vega2ndOrderImpact', '25RR Vega2ndOrderImpact',
                '10FLY Vega2ndOrderImpact', '25FLY Vega2ndOrderImpact', '25P Vega2ndOrderImpact',
                '10P Vega2ndOrderImpact', '10C Vega2ndOrderImpact', '25C Vega2ndOrderImpact'
              SORT BY $_id.CcyPair, Order
              PROJECT EXCLUDE Order
            }
            """;
        var state = AggregationDocument.ReadEither(source, "existing");
        foreach (var syntax in new[] { AggregationSyntax.Afh, AggregationSyntax.Json })
        {
            var formatted = AggregationDocument.Format(state, syntax);
            Assert.That(formatted.Stages, Has.Count.EqualTo(29));
            for (var i = 0; i < state.Stages.Count; i++)
            {
                Assert.That(AggregationDocument.Placeholders(formatted.Stages[i].Text),
                    Is.EqualTo(AggregationDocument.Placeholders(state.Stages[i].Text)));
                Assert.That(formatted.Stages[i].Text, Does.Not.Contain("__mango_parameter_"));
                BsonDocument Resolve(AggregationEditorStage stage)
                {
                    var json = AggregationDocument.Text(stage, AggregationSyntax.Json, "PnL")
                        .Replace("[EXTRA_FILTER]", "{}").Replace("[KEYS]", "\"Test\":\"$Test\"")
                        .Replace("[KEYS_FROM_ID_TO_ROOT]", "\"Test\":\"$_id.Test\"");
                    return NormalizeMatches(BsonDocument.Parse(json));
                }
                Assert.That(Resolve(formatted.Stages[i]), Is.EqualTo(Resolve(state.Stages[i])),
                    $"Stage {i + 1}: {formatted.Stages[i].Text}");
            }
            Assert.That(AggregationDocument.Export(formatted, syntax), Does.Contain("[EXTRA_FILTER]").And.Contain("[KEYS_FROM_ID_TO_ROOT]"));
        }
    }

    [Test]
    public void NativeDatePredicatesUseDateCallsAndPreserveTheirBsonValue()
    {
        foreach (var date in new[] { """{"$date":"2026-12-01T00:00:00Z"}""", """{"$date":{"$numberLong":"1796083200000"}}""" })
        foreach (var comparison in new[] { "", "$eq", "$gte" })
        {
            var condition = comparison.Length == 0 ? date : $$"""{"{{comparison}}":{{date}}}""";
            var source = "{\"$match\":{\"COB\":" + condition + "}}";
            var stage = AggregationDocument.Create(source, AggregationSyntax.Json);
            var afh = AggregationDocument.Text(stage, AggregationSyntax.Afh, "trades");
            Assert.That(afh, Does.StartWith("WHERE COB ").And.Contain("date( ").And.Not.Contain("JSON").And.Not.Contain(" IS "));
            Assert.That(NormalizeMatches(AggregationDocument.Json(AggregationDocument.Create(afh, AggregationSyntax.Afh), "trades")),
                Is.EqualTo(NormalizeMatches(BsonDocument.Parse(source))), source);
        }
        const string template = """{"$match":{"COB":{"$date":"2026-12-01T00:00:00Z"},"$and":[[EXTRA_FILTER]]}}""";
        var converted = AggregationDocument.Text(AggregationDocument.Create(template, AggregationSyntax.Json), AggregationSyntax.Afh, "trades");
        Assert.That(converted, Does.Contain("date( ").And.Contain("[EXTRA_FILTER]").And.Not.Contain("JSON"));
    }

    [Test]
    public void NativePredicatesDoNotInterpretLiteralOperatorObjectsAsExpressions()
    {
        const string source = """{"$match":{"value":{"$eq":{"$and":[{"a":1},{"b":2}]}},"date":{"$gt":{"$date":"2025-01-01T00:00:00Z"}},"array":[1,2]}}""";
        var afh = AggregationDocument.Text(AggregationDocument.Create(source, AggregationSyntax.Json), AggregationSyntax.Afh, "trades");
        Assert.That(NormalizeMatches(AggregationDocument.Json(AggregationDocument.Create(afh, AggregationSyntax.Afh), "trades")),
            Is.EqualTo(NormalizeMatches(BsonDocument.Parse(source))));
    }

    [TestCase("""{"$project":{"Type":"$RhoDetails.k","Data":{"$objectToArray":"$RhoDetails.v"},[KEYS]}}""", "PROJECT", "KEYS")]
    [TestCase("""{"$project":{"RhoDetails":{"$objectToArray":"$RhoDetails"},[KEYS]}}""", "PROJECT", "KEYS")]
    [TestCase("""{"$project":{"Data":{"$objectToArray":"$RhoDetails.v"},[KEYS_PRESERVE]}}""", "PROJECT", "KEYS_PRESERVE")]
    [TestCase("""{"$project":{"Data":{"$objectToArray":"$RhoDetails.v"},[KEYS_FROM_ID_TO_ROOT]}}""", "PROJECT", "KEYS_FROM_ID_TO_ROOT")]
    [TestCase("""{"$project":{"_id":{"Ccy":1,[KEYS_PRESERVE]},"Value":"$Data.Value"}}""", "PROJECT ID", "KEYS_PRESERVE")]
    [TestCase("""{"$group":{"_id":{"Curve":"$Curve",[KEYS]},"Total":{"$sum":"$Value"}}}""", "GROUP BY", "KEYS")]
    public void KeyTemplateCardsRenderNativeAfhWithoutChangingTheSource(string source, string keyword, string token)
    {
        var stage = AggregationDocument.Create(source, AggregationSyntax.Json);
        var display = AggregationDocument.Text(stage, AggregationSyntax.Afh, "trades");
        Assert.That(display.TrimStart(), Does.StartWith(keyword).And.Contain("[" + token + "]").And.Not.Contain("JSON [" + token + "]").And.Not.Contain("__ae_"));
        var resolvedDisplay = display.Replace("[" + token + "]", "__value AS __field");
        var displayedDocument = AggregationDocument.Json(AggregationDocument.Create(resolvedDisplay, AggregationSyntax.Afh), "trades");
        var sourceDocument = AggregationDocument.Json(AggregationDocument.Create(
            source.Replace("[" + token + "]", "\"__field\":\"$__value\""), AggregationSyntax.Json), "trades");
        Assert.That(displayedDocument, Is.EqualTo(sourceDocument));
        Assert.That(stage.Text, Is.EqualTo(source));
        Assert.That(AggregationDocument.Text(stage, AggregationSyntax.Json, "trades"), Is.EqualTo(source));
        var exported = AggregationDocument.Text(stage, AggregationSyntax.Afh, "trades");
        Assert.That(exported, Does.StartWith(keyword));
        var reimported = AggregationDocument.Create(exported, AggregationSyntax.Afh);
        Assert.That(AggregationDocument.Text(reimported, AggregationSyntax.Afh, "trades"), Does.StartWith(keyword));
        Assert.That(AggregationDocument.Json(AggregationDocument.Create(
            AggregationDocument.Text(reimported, AggregationSyntax.Json, "trades").Replace("[" + token + "]", "\"__field\":\"$__value\""),
            AggregationSyntax.Json), "trades"), Is.EqualTo(sourceDocument));
    }

    [Test]
    public void NativeKeyTemplatesKeepExactSameFieldAndDottedProjectionMappings()
    {
        const string source = """{"$project":{"Type":"$Type","Data":"$Data",[KEYS]}}""";
        var stage = AggregationDocument.Create(source, AggregationSyntax.Json);
        var display = AggregationDocument.Text(stage, AggregationSyntax.Afh, "trades");
        var resolved = AggregationDocument.Json(AggregationDocument.Create(
            display.Replace("[KEYS]", "__value AS __field"), AggregationSyntax.Afh), "trades");
        Assert.That(display.TrimStart(), Does.StartWith("PROJECT"));
        Assert.That(resolved["$project"], Is.EqualTo(new BsonDocument { { "Type", "$Type" }, { "Data", "$Data" }, { "__field", "$__value" } }));
        Assert.That(AggregationDocument.Text(stage, AggregationSyntax.Json, "trades"), Is.EqualTo(source));
        var dotted = AggregationDocument.Create("""{"$project":{"Items.Value":"$Items.Value",[KEYS]}}""", AggregationSyntax.Json);
        var dottedAfh = AggregationDocument.Text(dotted, AggregationSyntax.Afh, "trades");
        Assert.That(dottedAfh, Does.StartWith("PROJECT"));
        Assert.That(AggregationDocument.Json(AggregationDocument.Create(
            dottedAfh.Replace("[KEYS]", "__value AS __field"), AggregationSyntax.Afh), "trades")["$project"]["Items.Value"],
            Is.EqualTo(new BsonString("$Items.Value")));
    }

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    [NonParallelizable]
    public void JsonKeyTemplatesRoundTripAndResolveThroughTheAfhEngine(int keyCount)
    {
        const string additional = """
            {"$project":{"Keep":1,[KEYS_FROM_ID_TO_ROOT]}},
            {"$project":{"ByKey":[KEYS],"PreservedValue":[KEYS_PRESERVE]}},
            {"$facet":{"byKey":[{"$match":{"$and":[[EXTRA_FILTER]]}},{"$group":{"_id":{[KEYS]},"Count":{"$sum":1}}}]}},
            {"$project":{"First":{[KEYS]},"Preserved":{[KEYS_PRESERVE]},"Again":{[KEYS]}}}
            """;
        var source = RhoPivotTemplate.TrimEnd()[..^1] + ",\n" + additional + "\n]";
        var state = AggregationDocument.Read(source, AggregationSyntax.Json, "trades");
        var afh = AggregationDocument.Export(state, AggregationSyntax.Afh);
        Assert.That(AggregationDocument.Placeholders(afh),
            Is.EquivalentTo(new[] { "KEYS", "KEYS_PRESERVE", "KEYS_FROM_ID_TO_ROOT", "EXTRA_FILTER" }));
        var restored = AggregationDocument.Read(afh, AggregationSyntax.Afh, "trades");
        Assert.That(restored.Stages, Has.Count.EqualTo(state.Stages.Count));
        var json = AggregationDocument.Export(restored, AggregationSyntax.Json);
        var pivot = new PivotDefinition
        {
            PivotType = PivotTypeEnum.AggregationForHumans, CustomQuery = afh,
            KeyFields = new[] { "Desk", "Trade.Book" }.Take(keyCount).ToArray()
        };
        var filter = new FilterExpressionTree.ExpressionGroup
        {
            Children = [new FilterExpressionTree.FieldExpression
            {
                Field = "Book", Condition = FilterExpressionTree.FieldConditionType.EqualTo, Argument = "Rates"
            }]
        };
        var previous = PivotDefinition.ConvertToJson;
        var previousAfh = typeof(AfhHelpers).GetField("_prevConvertToJson", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null);
        try
        {
            AfhHelpers.Init();
            var actual = BsonSerializer.Deserialize<BsonArray>(AfhHelpers.ConvertToJson(pivot, filter, [], _ => "$sum"));
            var expectedState = AggregationDocument.Read(pivot.ResolveJsonQueryTemplate(source, filter, []), AggregationSyntax.Json, "trades");
            var roundTripState = AggregationDocument.Read(pivot.ResolveJsonQueryTemplate(json, filter, []), AggregationSyntax.Json, "trades");
            Assert.That(actual, Has.Count.EqualTo(state.Stages.Count));
            for (var i = 1; i < state.Stages.Count; i++)
            {
                var expected = AggregationDocument.Json(expectedState.Stages[i], "trades");
                Assert.That(NormalizeMatches(actual[i]), Is.EqualTo(NormalizeMatches(expected)), $"AFH execution stage {i + 1}");
                Assert.That(NormalizeMatches(AggregationDocument.Json(roundTripState.Stages[i], "trades")),
                    Is.EqualTo(NormalizeMatches(expected)), $"JSON round trip stage {i + 1}");
            }
            Assert.That(NormalizeMatches(actual[0]), Is.EqualTo(NormalizeMatches(AggregationDocument.Json(expectedState.Stages[0], "trades"))));
            Assert.That(pivot.CustomQuery, Is.EqualTo(afh));
            Assert.That(AggregationDocument.Export(state, AggregationSyntax.Json), Does.Contain("// select non-empty RhoImpact"));
            foreach (var slot in new[] { "[KEYS]", "JSON [KEYS]" })
            {
                var quotedPivot = pivot.Clone();
                quotedPivot.CustomQuery = """FROM "trades" PIPELINE { PROJECT "JSON [KEYS]" AS Literal, """ + slot + " }";
                var quoted = BsonSerializer.Deserialize<BsonArray>(AfhHelpers.ConvertToJson(quotedPivot, filter, [], _ => "$sum"));
                Assert.That(quoted[0]["$project"]["Literal"].AsString, Is.EqualTo("JSON [KEYS]"));
            }
            if (keyCount > 0)
            {
                var legacyPivot = pivot.Clone();
                legacyPivot.CustomQuery = """FROM "trades" PIPELINE { GROUP BY /*[KEYS]*/ LET sum(amount) AS Total }""";
                var legacy = BsonSerializer.Deserialize<BsonArray>(AfhHelpers.ConvertToJson(legacyPivot, filter, [], _ => "$sum"));
                Assert.That(legacy[0]["$group"]["_id"],
                    Is.EqualTo(keyCount == 1 ? (BsonValue)new BsonString("$" + pivot.KeyFields[0])
                        : new BsonDocument(pivot.KeyFields.Select(key => new BsonElement(key, "$" + key)))));
            }
        }
        finally
        {
            PivotDefinition.ConvertToJson = previous;
            typeof(AfhHelpers).GetField("_prevConvertToJson", BindingFlags.Static | BindingFlags.NonPublic)!.SetValue(null, previousAfh);
        }
    }

    [Test]
    public void JsonTemplateResolutionSkipsStringsAndCommentsAndRemovesEmptyMembers()
    {
        const string source = """
            DO {"$project":{
              [KEYS],
              "literal":{"$literal":"[KEYS_PRESERVE]"},
              // [KEYS_FROM_ID_TO_ROOT]
              "nested":{"Before":1,[KEYS_PRESERVE],"After":2},
              "last":{"Before":1,[KEYS_FROM_ID_TO_ROOT]}
            }}
            """;
        var pivot = new PivotDefinition();
        var resolved = pivot.ResolveJsonQueryTemplate(source, null, []);
        var stage = AggregationDocument.Create(resolved[3..], AggregationSyntax.Json);
        var project = AggregationDocument.Json(stage, "trades")["$project"];
        Assert.That(project["literal"]["$literal"].AsString, Is.EqualTo("[KEYS_PRESERVE]"));
        Assert.That(project["nested"], Is.EqualTo(new BsonDocument { { "Before", 1 }, { "After", 2 } }));
        Assert.That(project["last"], Is.EqualTo(new BsonDocument("Before", 1)));
        Assert.That(resolved, Does.Contain("// [KEYS_FROM_ID_TO_ROOT]"));
        var unknown = AggregationDocument.Create("""{"$project":{[UNKNOWN]}}""", AggregationSyntax.Json);
        var unknownAfh = AggregationDocument.Text(unknown, AggregationSyntax.Afh, "trades");
        Assert.That(unknownAfh, Does.Contain("[UNKNOWN]").And.Not.Contain("/*"));
        Assert.That(AggregationDocument.Text(AggregationDocument.Create(unknownAfh, AggregationSyntax.Afh),
            AggregationSyntax.Json, "trades"), Does.Contain("[UNKNOWN]"));
    }

    [TestCase(false, false)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(true, true)]
    [NonParallelizable]
    public void InlineJsonFilterUsesThePivotFilterOrAnEmptyObject(bool storedFilters, bool extraFilter)
    {
        const string stage = "WHERE [EXTRA_FILTER]";
        var pivot = new PivotDefinition
        {
            PivotType = PivotTypeEnum.AggregationForHumans,
            CustomQuery = "FROM \"trades\" PIPELINE { " + stage + " LIMIT 2 }",
            Filter = storedFilters ? """{"Desk":"FX"}""" : "",
            DrilldownFilter = storedFilters ? """{"Region":"EMEA"}""" : ""
        };
        var filter = extraFilter ? new FilterExpressionTree.ExpressionGroup
        {
            Children = [new FilterExpressionTree.FieldExpression
            {
                Field = "Book", Condition = FilterExpressionTree.FieldConditionType.EqualTo, Argument = "Rates"
            }]
        } : null;
        var previous = PivotDefinition.ConvertToJson;
        var field = typeof(AfhHelpers).GetField("_prevConvertToJson", BindingFlags.Static | BindingFlags.NonPublic)!;
        var previousAfh = field.GetValue(null);
        try
        {
            AfhHelpers.Init();
            var actual = BsonSerializer.Deserialize<BsonArray>(AfhHelpers.ConvertToJson(pivot, filter, [], _ => "$sum"));
            var conditions = new BsonArray();
            if (storedFilters) { conditions.Add(new BsonDocument("Desk", "FX")); conditions.Add(new BsonDocument("Region", "EMEA")); }
            if (extraFilter) conditions.Add(new BsonDocument("Book", "Rates"));
            BsonValue expected = conditions.Count switch
            {
                0 => new BsonDocument(),
                1 => conditions[0],
                _ => new BsonDocument("$and", conditions)
            };
            Assert.That(actual[0]["$match"], Is.EqualTo(expected));
            Assert.That(actual[1], Is.EqualTo(new BsonDocument("$limit", 2)));
            Assert.That(pivot.CustomQuery, Does.Contain(stage));
            foreach (var legacy in new[] { "WHERE { /*[EXTRA_FILTER]*/ }", "WHERE JSON { /*[EXTRA_FILTER]*/ }", "WHERE JSON [EXTRA_FILTER]" })
            {
                pivot.CustomQuery = "FROM \"trades\" PIPELINE { " + legacy + " LIMIT 2 }";
                Assert.That(BsonSerializer.Deserialize<BsonArray>(AfhHelpers.ConvertToJson(pivot, filter, [], _ => "$sum")), Is.EqualTo(actual));
            }
        }
        finally { PivotDefinition.ConvertToJson = previous; field.SetValue(null, previousAfh); }
    }

    [Test]
    public void InlineJsonFilterRecognitionRetainsQuotedLookalikesAndStageBoundaries()
    {
        const string source = """
            FROM "trades" PIPELINE {
              WHERE [EXTRA_FILTER]
              PROJECT "JSON { /*[EXTRA_FILTER]*/ }" AS Text
              LIMIT 2
            }
            """;
        var state = AggregationDocument.Read(source, AggregationSyntax.Afh, "trades");
        Assert.That(state.Stages, Has.Count.EqualTo(3));
        var json = AggregationDocument.Export(state, AggregationSyntax.Json);
        Assert.That(json, Does.Contain("[EXTRA_FILTER]").And.Contain("\"$limit\""));
        Assert.That(AggregationDocument.Text(
            AggregationDocument.Read(json, AggregationSyntax.Json, "trades").Stages[0], AggregationSyntax.Afh, "trades"),
            Is.EqualTo("WHERE [EXTRA_FILTER]"));
        Assert.That(json, Does.Contain("JSON { /*[EXTRA_FILTER]*/ }"));
    }

    [Test]
    public void DisabledNestedStagesPersistAndCloneIndependently()
    {
        var state = AggregationDocument.Read("""[{"$facet":{"items":[{"$sort":{"n":1}},{"$limit":3}]}},{"$skip":1}]""", AggregationSyntax.Json, "trades");
        state.Stages[0].Pipelines["/$facet/items"][1].Enabled = false;
        var text = AggregationDocument.Export(state, AggregationSyntax.Json, true);
        Assert.That(text, Does.Not.Contain("$limit"));
        var pivot = new PivotDefinition { CustomQuery = text, CustomQueryEditorState = state };
        var restored = BsonSerializer.Deserialize<PivotDefinition>(pivot.ToBson());
        var clone = restored.Clone();
        clone.CustomQueryEditorState!.Stages[0].Pipelines["/$facet/items"][1].Enabled = true;
        Assert.That(restored.CustomQueryEditorState!.Stages[0].Pipelines["/$facet/items"][1].Enabled, Is.False);
        Assert.That(AggregationDocument.Read(text, AggregationSyntax.Json, "trades", restored.CustomQueryEditorState).Stages[0].Pipelines["/$facet/items"], Has.Count.EqualTo(2));
    }

    [Test]
    public void MovingStagesBetweenContainersPreservesIdsAndUndo()
    {
        var document = AggregationDocument.Read("""[{"$limit":3},{"$facet":{"items":[]}}]""", AggregationSyntax.Json, "trades");
        var session = new AggregationEditorSession(document);
        var id = document.Stages[0].Id;
        var owner = document.Stages[1].Id;
        session.Move(id, owner, "/$facet/items", 0);
        Assert.That(session.Document.Stages, Has.Count.EqualTo(1));
        Assert.That(session.Document.Stages[0].Pipelines["/$facet/items"][0].Id, Is.EqualTo(id));
        Assert.Throws<ArgumentException>(() => session.Move(owner, owner, "/$facet/items", 0));
        session.Undo();
        Assert.That(session.Document.Stages[0].Id, Is.EqualTo(id));
        session.Redo();
        Assert.That(session.Document.Stages, Has.Count.EqualTo(1));
    }

    [Test]
    public void IllegalStageMoveLeavesTheOriginalDocumentAndHistoryIntact()
    {
        var state = AggregationDocument.Read("""[{"$geoNear":{"near":[0,0],"distanceField":"distance"}},{"$limit":3}]""", AggregationSyntax.Json, "trades");
        var session = new AggregationEditorSession(state);
        Assert.That(() => session.Move(state.Stages[0].Id, "", "", 2), Throws.Exception);
        Assert.That(session.Document.Stages[0].Id, Is.EqualTo(state.Stages[0].Id));
        Assert.That(session.CanUndo, Is.False);
    }

    [Test]
    public void IllegalPaletteInsertionLeavesTheOriginalBranchIntact()
    {
        var state = AggregationDocument.Read("""[{"$facet":{"items":[]}}]""", AggregationSyntax.Json, "trades");
        var session = new AggregationEditorSession(state);
        Assert.That(() => session.Insert(state.Stages[0], state.Stages[0].Id, "/$facet/items", 0), Throws.Exception);
        Assert.That(session.Document.Stages[0].Pipelines["/$facet/items"], Is.Empty);
        Assert.That(session.CanUndo, Is.False);
    }

    [Test]
    public void StandalonePipelineReaderRoundTripsTemplatesAndEmptyPipelines()
    {
        const string text = """[{"$group":{"_id":{[KEYS]}}}]""";
        var first = AggregationDocument.ReadEither(text, "trades");
        var exported = AggregationDocument.Export(first, AggregationSyntax.Json);
        var second = AggregationDocument.Read(exported, AggregationSyntax.Json, "trades");
        Assert.That(AggregationDocument.Equivalent(first.Stages[0], second.Stages[0], "trades"), Is.True);
        Assert.That(AggregationDocument.ReadEither("[]", "trades").Stages, Is.Empty);
    }

    [Test]
    public async Task DialogRetainsDisabledMetadataWhenExistingTextHasChanged()
    {
        var state = AggregationDocument.Read("""[{"$limit":3}]""", AggregationSyntax.Json, "trades");
        state.Stages[0].Enabled = false;
        var dialog = new AggregationEditorDialog();
        ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            ["Text"] = """[{"$limit":5}]""", ["Syntax"] = AggregationSyntax.Json, ["Collection"] = "trades", ["State"] = state
        }).SetParameterProperties(dialog);
        await Invoke(dialog, "OnInitialized");
        var draft = (AggregationEditorState)typeof(AggregationEditorDialog).GetField("_draft", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(dialog)!;
        Assert.That(draft.Stages[0].Enabled, Is.False);
        Assert.That(draft, Is.Not.SameAs(state));
        Assert.That(typeof(AggregationEditorDialog).GetField("_error", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(dialog), Is.Not.Null);
    }

    [TestCase(AggregationSyntax.Json, AggregationSyntax.Afh, false)]
    [TestCase(AggregationSyntax.Afh, AggregationSyntax.Json, false)]
    [TestCase(AggregationSyntax.Json, AggregationSyntax.Json, false)]
    [TestCase(AggregationSyntax.Afh, AggregationSyntax.Afh, false)]
    [TestCase(AggregationSyntax.Json, AggregationSyntax.Afh, true)]
    [TestCase(AggregationSyntax.Afh, AggregationSyntax.Json, true)]
    public async Task AcceptingDialogUsesSelectedSyntaxEvenWithoutEdits(AggregationSyntax initial, AggregationSyntax selected, bool textMode)
    {
        var state = AggregationDocument.Read("""[{"$limit":3},{"$skip":2}]""", AggregationSyntax.Json, "trades");
        state.Stages[1].Enabled = false;
        var text = AggregationDocument.Export(state, initial, true);
        var activator = new CapturingActivator();
        await using var services = Services(activator);
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<AggregationEditorDialog>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Text"] = text, ["Syntax"] = initial, ["Collection"] = "trades", ["State"] = state
            }));
            var editor = activator.Components.OfType<AggregationEditor>().Single();
            var dialog = activator.Components.OfType<AggregationEditorDialog>().Single();
            await Invoke(editor, "SetSyntax", selected);
            if (textMode)
            {
                await Invoke(dialog, "Switch");
                await dialog.SetParametersAsync(ParameterView.Empty);
                Assert.That(root.ToHtmlString(), Does.Contain("Query template (" + selected + ")"));
            }
            var accepted = (AggregationEditorState)typeof(AggregationEditorDialog)
                .GetMethod("PrepareResult", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(dialog, null)!;
            Assert.That(accepted.Syntax, Is.EqualTo(selected));
            Assert.That(accepted.ExportedText.TrimStart(), Does.StartWith(selected == AggregationSyntax.Afh ? "FROM" : "["));
            Assert.That(accepted.Stages[1].Enabled, Is.False);
            Assert.That(accepted.Stages[1].Id, Is.EqualTo(state.Stages[1].Id));
            Assert.That(state.Syntax, Is.EqualTo(initial), "Preparing a result must not mutate the caller's saved document.");
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ArbitraryParametersRetainNestedPositionsRolesAndRepeatedOccurrences(bool emptyMembers)
    {
        const string source = """
            {"$facet":{"branch":[
              {"$match":{"$or":[[PREDICATE],{"$and":[{"a":1},[PREDICATE]]}]}},
              {"$project":{"before":1,[MEMBERS],"value":[VALUE],"after":1}}
            ]}}
            """;
        var parameters = new Dictionary<string, JsonNode>
        {
            ["[PREDICATE]"] = JsonNode.Parse("""{"Book":"Rates"}""")!,
            ["[MEMBERS]"] = JsonNode.Parse(emptyMembers ? "{}" : """{"Desk":"$Desk","Trade Book":"$Trade.Book"}""")!,
            ["[VALUE]"] = JsonValue.Create(7)!
        };
        var stage = AggregationDocument.Create(source, AggregationSyntax.Json);
        var afh = AggregationDocument.Text(stage, AggregationSyntax.Afh, "trades");
        Assert.That(afh, Does.Not.Contain("/*"));
        var template = AggregationTemplate.Afh("FROM \"trades\" PIPELINE { " + afh + " }");
        var resolved = template.Resolve(LanguageParser.ParseScriptToAST(template.ParsingSource).AsJson()!, token => parameters[token]);
        var expected = BsonDocument.Parse(source.Replace("[PREDICATE]", """{"Book":"Rates"}""")
            .Replace("[MEMBERS],", emptyMembers ? "" : "\"Desk\":\"$Desk\",\"Trade Book\":\"$Trade.Book\",")
            .Replace("[VALUE]", "7"));
        Assert.That(BsonSerializer.Deserialize<BsonArray>(resolved.ToJsonString())[0], Is.EqualTo(expected));
        var json = AggregationDocument.Text(AggregationDocument.Create(afh, AggregationSyntax.Afh), AggregationSyntax.Json, "trades");
        var roundTrip = AggregationTemplate.Json(json);
        var masked = JsonNode.Parse(AggregationDocument.Json(
            AggregationDocument.Create(roundTrip.ParsingSource, AggregationSyntax.Json), "trades").ToJson())!;
        Assert.That(BsonDocument.Parse(roundTrip.Resolve(masked, token => parameters[token]).ToJsonString()), Is.EqualTo(expected));
    }

    [TestCase("""{"$project":{[KEYS] /* retained */, "after":1}}""")]
    [TestCase("""{"$project":{"before":1, /* retained */ [KEYS]}}""")]
    [TestCase("""{"$project":{[KEYS], /* retained */ [KEYS_PRESERVE]}}""")]
    public void EmptyMembersRemoveOnlyTheirSeparatorAndLeaveComments(string source)
    {
        var pivot = new PivotDefinition();
        var resolved = pivot.ResolveJsonQueryTemplate(source, null, []);
        Assert.That(resolved, Does.Contain("/* retained */"));
        Assert.That(() => AggregationDocument.Json(AggregationDocument.Create(resolved, AggregationSyntax.Json), "trades"), Throws.Nothing);
    }

    [Test]
    public void JsonExecutionDoesNotExpandQuotedParametersOrOrdinaryComments()
    {
        const string source = """
            {"$project":{"literal":"[KEYS] /*[EXTRA_FILTER]*/","escaped":"\"[KEYS]\"",
            /* mention [KEYS] without expanding it */
            [KEYS]}}
            """;
        var pivot = new PivotDefinition { KeyFields = ["Desk"] };
        var resolved = pivot.ResolveJsonQueryTemplate(source, null, []);
        var project = AggregationDocument.Json(AggregationDocument.Create(resolved, AggregationSyntax.Json), "trades")["$project"];
        Assert.That(project["literal"].AsString, Is.EqualTo("[KEYS] /*[EXTRA_FILTER]*/"));
        Assert.That(project["escaped"].AsString, Is.EqualTo("\"[KEYS]\""));
        Assert.That(project["Desk"].AsString, Is.EqualTo("$Desk"));
        Assert.That(resolved, Does.Contain("/* mention [KEYS] without expanding it */"));
        Assert.That(() => pivot.ResolveJsonQueryTemplate("""{"$match":[UNREGISTERED]}""", null, []),
            Throws.InvalidOperationException.With.Message.Contains("[UNREGISTERED]"));
    }

    [Test]
    public void NativeParametersKeepTheirRolesInNestedFieldsExpressionsAndRawJson()
    {
        const string source = """
            FROM "trades" PIPELINE {
              WHERE [PREDICATE] OR (active == 1 AND [PREDICATE])
              PROJECT [FIELDS], [VALUE] AS Scalar, JSON {[NESTED]} AS Raw,
                      {[NESTED]} AS Object, [[VALUE] AS item] AS Array
              DO {"$match":{"$or":[[PREDICATE],{"x":1}]}}
              LIMIT 2
            }
            """;
        var state = AggregationDocument.Read(source, AggregationSyntax.Afh, "trades");
        Assert.That(state.Stages, Has.Count.EqualTo(4));
        var template = AggregationTemplate.Afh(source);
        var parameters = new Dictionary<string, JsonNode>
        {
            ["[PREDICATE]"] = JsonNode.Parse("""{"Book":"Rates"}""")!,
            ["[FIELDS]"] = JsonNode.Parse("""{"Desk":"$Desk"}""")!,
            ["[NESTED]"] = JsonNode.Parse("""{"X":"$X"}""")!,
            ["[VALUE]"] = JsonValue.Create(7)!
        };
        var json = template.Resolve(LanguageParser.ParseScriptToAST(template.ParsingSource).AsJson()!, token => parameters[token]);
        var actual = BsonSerializer.Deserialize<BsonArray>(json.ToJsonString());
        var expected = BsonSerializer.Deserialize<BsonArray>("""
            [{"$match":{"$or":[{"Book":"Rates"},{"$and":[{"active":1},{"Book":"Rates"}]}]}},
             {"$project":{"Desk":"$Desk","Scalar":7,"Raw":{"X":"$X"},"Object":{"X":"$X"},"Array":[{"item":7}]}},
             {"$match":{"$or":[{"Book":"Rates"},{"x":1}]}},
             {"$limit":2}]
            """);
        Assert.That(actual, Is.EqualTo(expected));
        var exported = AggregationDocument.Export(state, AggregationSyntax.Json);
        Assert.That(AggregationDocument.Placeholders(exported), Is.EquivalentTo(new[] { "PREDICATE", "FIELDS", "VALUE", "NESTED" }));
    }

    [Test]
    public void OrdinaryBooleanNullAndAfhFieldArraysAreNotPlaceholders()
    {
        Assert.That(AggregationDocument.Placeholders("[true] [false] [null] [Desk] [amount]"), Is.Empty);
        var state = AggregationDocument.Read("""[{"$project":{"a":[true],"b":[false],"c":[null]}}]""", AggregationSyntax.Json, "trades");
        Assert.That(AggregationDocument.Json(state.Stages[0], "trades")["$project"]["a"][0].AsBoolean, Is.True);
    }

    [TestCase(1)]
    [TestCase(3)]
    [TestCase(10)]
    public void LargePreviewHasBoundedPayloadAndExplicitElision(int count)
    {
        var document = new BsonDocument
        {
            { "large", new string('\u0001', 1_000_000) },
            { "array", new BsonArray(Enumerable.Range(0, 10000).Select(i => new BsonDocument("number", i))) }
        };
        var documents = Enumerable.Repeat(document, count).ToArray();
        var nodes = AggregationPreviewNode.Build(documents);
        var payload = JsonSerializer.SerializeToUtf8Bytes(new AggregationPreviewResult(nodes, true, AggregationFields.Observe(documents)));
        Assert.That(payload.Length, Is.LessThanOrEqualTo(128 * 1024));
        Assert.That(All(nodes).Any(n => n.Truncated), Is.True);
        Assert.That(All(nodes).Count(), Is.LessThanOrEqualTo(1000));
        Assert.That(nodes.All(n => n.Children.Count > 0), Is.True);
        Assert.That(nodes.All(n => n.Children[0].Children.Count > 0), Is.True);
        static IEnumerable<AggregationPreviewNode> All(IEnumerable<AggregationPreviewNode> entries)
            => entries.SelectMany(n => new[] { n }.Concat(All(n.Children)));
    }

    [Test]
    public void FieldsReflectGroupShapeBeforeAnyPreviewRuns()
    {
        var state = AggregationDocument.Read("""[{"$group":{"_id":{"Desk":"$Desk","Book":"$Book"},"Total":{"$sum":"$amount"}}},{"$sort":{"Total":-1}}]""", AggregationSyntax.Json, "trades");
        var fields = AggregationFields.Input(state, state.Stages[1].Id, [new("amount", "Double", "metadata")]);
        Assert.That(fields.Select(f => f.Path), Does.Contain("_id.Desk"));
        Assert.That(fields.Select(f => f.Path), Does.Contain("Total"));
        Assert.That(fields.Select(f => f.Path), Does.Not.Contain("amount"));
    }

    [Test]
    public void ContextualPrefixTruncatesOnlySelectedBranchAndOuterSuffix()
    {
        var state = AggregationDocument.Read("""[{"$match":{}},{"$facet":{"items":[{"$sort":{"n":1}},{"$limit":4}],"totals":[{"$count":"total"}]}},{"$skip":5}]""", AggregationSyntax.Json, "trades");
        var id = state.Stages[1].Pipelines["/$facet/items"][0].Id;
        var prefix = AggregationDocument.Prefix(state, id);
        Assert.That(prefix.Stages, Has.Count.EqualTo(2));
        Assert.That(prefix.Stages[1].Pipelines["/$facet/items"], Has.Count.EqualTo(1));
        Assert.That(prefix.Stages[1].Pipelines["/$facet/totals"], Has.Count.EqualTo(1));
        Assert.That(state.Stages, Has.Count.EqualTo(3));
    }

    [Test]
    public async Task SchedulerCoalescesEditsAndCancelsRunningRevision()
    {
        var delays = new List<TaskCompletionSource>();
        await using var scheduler = new AggregationPreviewScheduler((duration, token) =>
        {
            Assert.That(duration, Is.EqualTo(TimeSpan.FromMilliseconds(600)));
            var source = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            token.Register(() => source.TrySetCanceled(token));
            delays.Add(source);
            return source.Task;
        });
        var count = 0;
        var first = scheduler.Schedule(_ => { count++; return Task.CompletedTask; });
        var second = scheduler.Schedule(_ => { count++; return Task.CompletedTask; });
        delays[1].SetResult();
        await Task.WhenAll(first, second);
        Assert.That(count, Is.EqualTo(1));
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelled = false;
        var running = scheduler.Schedule(async token =>
        {
            started.SetResult();
            try { await Task.Delay(Timeout.Infinite, token); }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { cancelled = true; throw; }
        }, immediately: true);
        await started.Task;
        var replacement = scheduler.Schedule(_ => { count++; return Task.CompletedTask; }, immediately: true);
        await Task.WhenAll(running, replacement);
        Assert.That(cancelled, Is.True);
        Assert.That(count, Is.EqualTo(2));
    }

    [TestCase(AggregationSyntax.Afh)]
    [TestCase(AggregationSyntax.Json)]
    public async Task SelectedSourceAutomaticallyAppliesAfter600MillisecondsAndRetainsInvalidDrafts(AggregationSyntax syntax)
    {
        var stage = AggregationDocument.Read("""[{"$limit":3}]""", AggregationSyntax.Json, "trades").Stages[0];
        var activator = new CapturingActivator();
        await using var services = Services(activator);
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var updates = new List<AggregationEditorStage>();
            var root = await renderer.RenderComponentAsync<AggregationStageSource>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Stage"] = stage, ["Syntax"] = syntax,
                ["Changed"] = EventCallback.Factory.Create<AggregationEditorStage>(this, value => updates.Add(value))
            }));
            var source = activator.Components.OfType<AggregationStageSource>().Single();
            var code = activator.Components.OfType<FormCodeEditor>().Single();
            var delays = new List<TaskCompletionSource>();
            typeof(AggregationStageSource).GetField("_applyScheduler", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(source,
                new AggregationPreviewScheduler((duration, token) =>
                {
                    Assert.That(duration, Is.EqualTo(TimeSpan.FromMilliseconds(600)));
                    var delay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    token.Register(() => delay.TrySetCanceled(token));
                    delays.Add(delay);
                    return delay.Task;
                }));
            async Task Complete()
            {
                var pending = (Task)typeof(AggregationStageSource).GetField("_pendingApply", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(source)!;
                delays[^1].SetResult();
                await pending;
            }
            string Limit(int value) => syntax == AggregationSyntax.Afh ? $"LIMIT {value}" : $$"""{"$limit":{{value}}}""";
            Assert.That(code.ImmediateChanges, Is.True, "The host's 1000 ms typing debounce must not precede the 600 ms application delay.");
            Assert.That(root.ToHtmlString(), Does.Not.Contain("Apply stage source").And.Not.Contain("Stage source (").And.Not.Contain("Tokens are preserved"));
            await code.UpdateScriptField(Limit(4));
            await code.UpdateScriptField(Limit(7));
            Assert.That(updates, Is.Empty);
            Assert.That(delays[0].Task.IsCanceled, Is.True);
            await Complete();
            Assert.That(updates, Has.Count.EqualTo(1));
            Assert.That(AggregationDocument.Json(updates[0], "trades")["$limit"].AsInt32, Is.EqualTo(7));
            await code.UpdateScriptField("invalid stage source");
            await Complete();
            Assert.That(updates, Has.Count.EqualTo(1));
            Assert.That(code.Text, Is.EqualTo("invalid stage source"));
            Assert.That(root.ToHtmlString(), Does.Contain("role=\"alert\""));
            await code.UpdateScriptField(Limit(7));
            Assert.That(root.ToHtmlString(), Does.Not.Contain("role=\"alert\""), "Returning to the last valid source clears its error without requiring another application.");
            await code.UpdateScriptField(Limit(9));
            await Complete();
            Assert.That(updates, Has.Count.EqualTo(2));
            Assert.That(AggregationDocument.Json(updates[1], "trades")["$limit"].AsInt32, Is.EqualTo(9));
            Assert.That(root.ToHtmlString(), Does.Not.Contain("role=\"alert\""));
            await code.UpdateScriptField(Limit(10));
            await source.DisposeAsync();
            Assert.That(delays[^1].Task.IsCanceled, Is.True);
            Assert.That(updates, Has.Count.EqualTo(2));
        });
    }

    [Test]
    public async Task AutomaticApplicationDoesNotOverwriteTypingDuringACommit()
    {
        var stage = AggregationDocument.Read("""[{"$limit":3}]""", AggregationSyntax.Json, "trades").Stages[0];
        var activator = new CapturingActivator();
        await using var services = Services(activator);
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            AggregationStageSource? source = null;
            var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var updates = new List<AggregationEditorStage>();
            await renderer.RenderComponentAsync<AggregationStageSource>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Stage"] = stage, ["Syntax"] = AggregationSyntax.Afh,
                ["Changed"] = EventCallback.Factory.Create<AggregationEditorStage>(this, async value =>
                {
                    updates.Add(value);
                    if (updates.Count == 1) { entered.SetResult(); await release.Task; }
                    await source!.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Stage"] = value }));
                })
            }));
            source = activator.Components.OfType<AggregationStageSource>().Single();
            var code = activator.Components.OfType<FormCodeEditor>().Single();
            var delays = new List<TaskCompletionSource>();
            typeof(AggregationStageSource).GetField("_applyScheduler", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(source,
                new AggregationPreviewScheduler((_, token) =>
                {
                    var delay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    token.Register(() => delay.TrySetCanceled(token));
                    delays.Add(delay);
                    return delay.Task;
                }));
            var pending = typeof(AggregationStageSource).GetField("_pendingApply", BindingFlags.NonPublic | BindingFlags.Instance)!;
            await code.UpdateScriptField("LIMIT 4");
            var first = (Task)pending.GetValue(source)!;
            delays[0].SetResult();
            await entered.Task;
            await code.UpdateScriptField("LIMIT 7");
            var second = (Task)pending.GetValue(source)!;
            release.SetResult();
            await first;
            Assert.That(code.Text, Is.EqualTo("LIMIT 7"));
            delays[1].SetResult();
            await second;
            Assert.That(updates.Select(s => AggregationDocument.Json(s, "trades")["$limit"].AsInt32), Is.EqualTo(new[] { 4, 7 }));
        });
    }

    [Test]
    public async Task SelectedStageSourceEditPreservesDisabledNestedStages()
    {
        var state = AggregationDocument.Read("""[{"$lookup":{"from":"other","as":"joined","pipeline":[{"$limit":3}]}}]""", AggregationSyntax.Json, "trades");
        var stage = state.Stages[0];
        stage.Pipelines["/$lookup/pipeline"][0].Enabled = false;
        var activator = new CapturingActivator();
        await using var services = Services(activator);
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        AggregationEditorStage? replacement = null;
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync<AggregationStageSource>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Stage"] = stage, ["Collection"] = "trades",
                ["Changed"] = EventCallback.Factory.Create<AggregationEditorStage>(this, value => replacement = value)
            }));
            await activator.Components.OfType<FormCodeEditor>().Single().UpdateScriptField(
                """{"$lookup":{"from":"other","as":"renamed","pipeline":[]}}""");
            await activator.Components.OfType<AggregationStageSource>().Single().ApplyPending();
        });
        Assert.That(replacement!.Pipelines["/$lookup/pipeline"][0].Enabled, Is.False);
        Assert.That(replacement.Pipelines["/$lookup/pipeline"][0].Id, Is.EqualTo(stage.Pipelines["/$lookup/pipeline"][0].Id));
        Assert.That(AggregationDocument.Json(replacement, "trades")["$lookup"]["as"].AsString, Is.EqualTo("renamed"));
    }

    [Test]
    public async Task SelectedStageAndGeneratedSourceFollowSyntaxAndApplyConvertedEdits()
    {
        const string source = """[{"$project":{"Type":"$RhoDetails.k","Data":{"$objectToArray":"$RhoDetails.v"},[KEYS]}}]""";
        var state = AggregationDocument.Read(source, AggregationSyntax.Json, "trades");
        var activator = new CapturingActivator();
        await using var services = Services(activator);
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            AggregationEditorState? changed = null;
            var root = await renderer.RenderComponentAsync<AggregationEditor>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Value"] = state,
                ["ValueChanged"] = EventCallback.Factory.Create<AggregationEditorState>(this, value => changed = value)
            }));
            var editor = activator.Components.OfType<AggregationEditor>().Single();
            var inspector = activator.Components.OfType<AggregationStageSource>().Single();
            var stageSource = typeof(AggregationStageSource).GetField("_source", BindingFlags.NonPublic | BindingFlags.Instance)!;
            var generated = typeof(AggregationEditor).GetField("_import", BindingFlags.NonPublic | BindingFlags.Instance)!;
            Assert.That((string)stageSource.GetValue(inspector)!, Does.StartWith("PROJECT").And.Contain("[KEYS]").And.Not.Contain("JSON [KEYS]"));
            Assert.That((string)generated.GetValue(editor)!, Does.StartWith("FROM").And.Contain("PROJECT").And.Contain("[KEYS]"));
            await inspector.ApplyPending();
            Assert.That(changed, Is.Null, "Applying unchanged generated AFH must preserve the original JSON and comments.");
            await activator.Components.OfType<FormCodeEditor>().Single().UpdateScriptField(
                ((string)stageSource.GetValue(inspector)!).Replace("AS Type", "AS Kind"));
            await Invoke(editor, "SetSyntax", AggregationSyntax.Json);
            await editor.SetParametersAsync(ParameterView.Empty);
            Assert.That(root.ToHtmlString(), Does.Contain("template import (Json)"));
            Assert.That((string)stageSource.GetValue(inspector)!, Does.Contain("\"Kind\"").And.Contain("[KEYS]").And.Not.Contain("PROJECT"));
            Assert.That((string)generated.GetValue(editor)!, Does.StartWith("[").And.Contain("\"Type\""));
            await inspector.ApplyPending();
            Assert.That(changed, Is.Not.Null);
            await editor.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Value"] = changed }));
            Assert.That(changed!.Syntax, Is.EqualTo(AggregationSyntax.Json));
            Assert.That(changed.ExportedText, Does.Contain("\"Kind\"").And.Contain("[KEYS]"));
            Assert.That((string)generated.GetValue(editor)!, Does.Contain("\"Kind\""));
            await Invoke(editor, "SetSyntax", AggregationSyntax.Afh);
            await editor.SetParametersAsync(ParameterView.Empty);
            Assert.That(root.ToHtmlString(), Does.Contain("template import (Afh)"));
            Assert.That((string)stageSource.GetValue(inspector)!, Does.StartWith("PROJECT").And.Contain("AS Kind"));
            Assert.That((string)generated.GetValue(editor)!, Does.StartWith("FROM").And.Contain("AS Kind").And.Contain("[KEYS]"));
        });
    }

    [Test]
    public async Task MatchCardHelpAndGeneratedCodeUseTheSelectedSyntax()
    {
        var state = AggregationDocument.Read("""[{"$match":{"$and":[[EXTRA_FILTER]]}}]""", AggregationSyntax.Json, "trades");
        var activator = new CapturingActivator();
        await using var services = Services(activator);
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<AggregationEditor>(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Value"] = state }));
            var editor = activator.Components.OfType<AggregationEditor>().Single();
            var inspector = activator.Components.OfType<AggregationStageSource>().Single();
            var source = typeof(AggregationStageSource).GetField("_source", BindingFlags.NonPublic | BindingFlags.Instance)!;
            var generated = typeof(AggregationEditor).GetField("_import", BindingFlags.NonPublic | BindingFlags.Instance)!;
            void AssertSelectedMode(string mode)
            {
                var pressed = System.Text.RegularExpressions.Regex.Matches(root.ToHtmlString(), """<button[^>]*aria-pressed="true"[^>]*>(AFH|JSON)</button>""");
                Assert.That(pressed.Count, Is.EqualTo(1));
                Assert.That(pressed[0].Groups[1].Value, Is.EqualTo(mode));
            }
            AssertSelectedMode("AFH");
            Assert.That(root.ToHtmlString(), Does.Contain("WHERE syntax").And.Not.Contain("ae-inspector"));
            Assert.That(activator.Components.OfType<FormCodeEditor>().Single().MediaType, Is.EqualTo("text/x-afh"));
            Assert.That(editor.Name(state.Stages[0]), Is.EqualTo("WHERE"));
            Assert.That(source.GetValue(inspector), Is.EqualTo("WHERE [EXTRA_FILTER]"));
            Assert.That(root.ToHtmlString(), Does.Not.Contain("Unresolved template fragments").And.Not.Contain("Tokens are preserved"));
            Assert.That((string)generated.GetValue(editor)!, Does.Contain("WHERE [EXTRA_FILTER]").And.Not.Contain("\"$and\""));
            await Invoke(editor, "SetSyntax", AggregationSyntax.Json);
            await editor.SetParametersAsync(ParameterView.Empty);
            AssertSelectedMode("JSON");
            Assert.That(editor.Name(state.Stages[0]), Is.EqualTo("$match"));
            Assert.That(root.ToHtmlString(), Does.Contain("$match syntax"));
            Assert.That(activator.Components.OfType<FormCodeEditor>().Single().MediaType, Is.EqualTo("application/json"));
            Assert.That((string)source.GetValue(inspector)!, Does.Contain("\"$match\"").And.Contain("[EXTRA_FILTER]"));
            Assert.That((string)generated.GetValue(editor)!, Does.StartWith("[").And.Contain("\"$match\""));
            await Invoke(editor, "SetSyntax", AggregationSyntax.Afh);
            await editor.SetParametersAsync(ParameterView.Empty);
            AssertSelectedMode("AFH");
            Assert.That(editor.Name(state.Stages[0]), Is.EqualTo("WHERE"));
            Assert.That(source.GetValue(inspector), Is.EqualTo("WHERE [EXTRA_FILTER]"));
        });
    }

    [Test]
    public async Task SyntaxSwitchesPreservePendingGeneratedSourceAndRejectInvalidDrafts()
    {
        var state = AggregationDocument.Read("""[{"$limit":3}]""", AggregationSyntax.Json, "trades");
        var activator = new CapturingActivator();
        await using var services = Services(activator);
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<AggregationEditor>(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Value"] = state }));
            var editor = activator.Components.OfType<AggregationEditor>().Single();
            var inspector = activator.Components.OfType<AggregationStageSource>().Single();
            var generated = typeof(AggregationEditor).GetField("_import", BindingFlags.NonPublic | BindingFlags.Instance)!;
            var stageSource = typeof(AggregationStageSource).GetField("_source", BindingFlags.NonPublic | BindingFlags.Instance)!;
            generated.SetValue(editor, """FROM "trades" PIPELINE { LIMIT 7 }""");
            await Invoke(editor, "SetSyntax", AggregationSyntax.Json);
            await editor.SetParametersAsync(ParameterView.Empty);
            Assert.That(BsonSerializer.Deserialize<BsonArray>((string)generated.GetValue(editor)!)[0]["$limit"].AsInt32, Is.EqualTo(7));
            Assert.That(state.Stages[0].Text, Does.Contain("3"));
            await activator.Components.OfType<FormCodeEditor>().Single().UpdateScriptField("[broken stage source");
            var generatedBefore = (string)generated.GetValue(editor)!;
            await Invoke(editor, "SetSyntax", AggregationSyntax.Afh);
            await editor.SetParametersAsync(ParameterView.Empty);
            Assert.That(root.ToHtmlString(), Does.Contain("Cannot switch syntax:"));
            Assert.That(activator.Components.OfType<FormCodeEditor>().Single().MediaType, Is.EqualTo("application/json"));
            Assert.That(stageSource.GetValue(inspector), Is.EqualTo("[broken stage source"));
            Assert.That(generated.GetValue(editor), Is.EqualTo(generatedBefore));
            await activator.Components.OfType<FormCodeEditor>().Single().UpdateScriptField("""{"$limit":3}""");
            generated.SetValue(editor, "[broken generated source");
            await Invoke(editor, "SetSyntax", AggregationSyntax.Afh);
            await editor.SetParametersAsync(ParameterView.Empty);
            Assert.That(root.ToHtmlString(), Does.Contain("template import (Json)").And.Contain("Cannot switch syntax:"));
            Assert.That(generated.GetValue(editor), Is.EqualTo("[broken generated source"));
        });
    }

    [Test]
    public async Task OnlySelectedStageIsEditableAndReferenceContainsHelpBeforeFields()
    {
        var state = AggregationDocument.Read("""[{"$limit":3},{"$skip":1}]""", AggregationSyntax.Json, "trades");
        var activator = new CapturingActivator();
        await using var services = Services(activator);
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<AggregationEditor>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Value"] = state, ["ReadOnly"] = true
            }));
            var html = root.ToHtmlString();
            var referenceStart = html.IndexOf("class=\"ae-reference\"", StringComparison.Ordinal);
            Assert.That(referenceStart, Is.GreaterThan(0));
            Assert.That(html[..referenceStart], Does.Not.Contain("Fields entering selection").And.Contain("ae-stage-code").And.Contain("ae-stage-source"));
            var reference = html[referenceStart..];
            Assert.That(reference.IndexOf("LIMIT syntax", StringComparison.Ordinal),
                Is.LessThan(reference.IndexOf("Fields entering selection", StringComparison.Ordinal)));
            Assert.That(html, Does.Not.Contain("ae-inspector"));
            var iconActions = System.Text.RegularExpressions.Regex.Matches(html,
                """<button[^>]*disabled[^>]*title="(Move up|Move down|Duplicate|Delete)" aria-label="\1">\s*<span class="ui-icon-font [^"]+" aria-hidden="true"></span>\s*</button>""");
            Assert.That(iconActions.Count, Is.EqualTo(state.Stages.Count * 4),
                "Every stage action must be icon-only, accessibly named, and disabled in a read-only editor.");
            Assert.That(activator.Components.OfType<FormCodeEditor>().Count(), Is.EqualTo(1));
            Assert.That(activator.Components.OfType<FormCodeEditor>().Single().Readonly, Is.True);
            await activator.Components.OfType<FormCodeEditor>().Single().UpdateScriptField("LIMIT 9");
            Assert.That(await activator.Components.OfType<AggregationEditor>().Single().ApplyStageSource(), Is.False);
            Assert.That(state.Stages[0].Text, Does.Contain("3"));
        });
    }

    [Test]
    public async Task SelectingAnotherStageAppliesValidSourceAndRetainsInvalidDraft()
    {
        var state = AggregationDocument.Read("""[{"$limit":3},{"$skip":1}]""", AggregationSyntax.Json, "trades");
        var activator = new CapturingActivator();
        await using var services = Services(activator);
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            AggregationEditorState? changed = null;
            var root = await renderer.RenderComponentAsync<AggregationEditor>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Value"] = state, ["ValueChanged"] = EventCallback.Factory.Create<AggregationEditorState>(this, value => changed = value)
            }));
            var editor = activator.Components.OfType<AggregationEditor>().Single();
            await activator.Components.OfType<FormCodeEditor>().Single().UpdateScriptField("LIMIT 7");
            await editor.Select(state.Stages[1].Id);
            Assert.That(AggregationDocument.Json(changed!.Stages[0], "trades")["$limit"], Is.EqualTo(new BsonInt32(7)));
            Assert.That(editor.Selected!.Id, Is.EqualTo(state.Stages[1].Id));
            await activator.Components.OfType<FormCodeEditor>().Last().UpdateScriptField("SKIP ???");
            await editor.Select(state.Stages[0].Id);
            Assert.That(editor.Selected!.Id, Is.EqualTo(state.Stages[1].Id));
            Assert.That(activator.Components.OfType<FormCodeEditor>().Last().Text, Is.EqualTo("SKIP ???"));
            Assert.That(root.ToHtmlString(), Does.Contain("role=\"alert\""));
            Assert.That(AggregationDocument.Json(changed.Stages[1], "trades")["$skip"], Is.EqualTo(new BsonInt32(1)));
        });
    }

    [Test]
    public async Task DialogSwitchToTextAppliesPendingSelectedStageSource()
    {
        var activator = new CapturingActivator();
        await using var services = Services(activator);
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync<AggregationEditorDialog>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Text"] = """[{"$limit":3}]""", ["Syntax"] = AggregationSyntax.Json, ["Collection"] = "trades"
            }));
            var dialog = activator.Components.OfType<AggregationEditorDialog>().Single();
            await activator.Components.OfType<FormCodeEditor>().Single().UpdateScriptField("LIMIT 7");
            await Invoke(dialog, "Switch");
            var accepted = (AggregationEditorState)typeof(AggregationEditorDialog)
                .GetMethod("PrepareResult", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(dialog, null)!;
            Assert.That(accepted.Syntax, Is.EqualTo(AggregationSyntax.Afh));
            Assert.That(accepted.ExportedText, Does.Contain("LIMIT 7"));
            var textEditor = activator.Components.OfType<FormCodeEditor>().Last();
            Assert.That(textEditor.MediaType, Is.EqualTo("text/x-afh"));
            Assert.That(textEditor.Text, Does.Contain("LIMIT 7"));
            await textEditor.UpdateScriptField("""FROM "trades" PIPELINE { LIMIT 9 }""");
            await Invoke(dialog, "Switch");
            await Invoke(dialog, "Switch");
            Assert.That(activator.Components.OfType<FormCodeEditor>().Last().Text, Does.Contain("LIMIT 9"));
        });
    }

    [Test]
    public async Task MovingSelectedStageIntoBranchPreservesPendingSource()
    {
        var state = AggregationDocument.Read("""[{"$limit":3},{"$facet":{"Items":[{"$skip":1}]}}]""", AggregationSyntax.Json, "trades");
        var activator = new CapturingActivator();
        await using var services = Services(activator);
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            AggregationEditorState? changed = null;
            await renderer.RenderComponentAsync<AggregationEditor>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Value"] = state, ["ValueChanged"] = EventCallback.Factory.Create<AggregationEditorState>(this, value => changed = value)
            }));
            var editor = activator.Components.OfType<AggregationEditor>().Single();
            await activator.Components.OfType<FormCodeEditor>().Single().UpdateScriptField("LIMIT 7");
            await editor.Drop(state.Stages[0].Id, "", state.Stages[1].Id, "/$facet/Items", 0);
            var moved = changed!.Stages.Single().Pipelines["/$facet/Items"][0];
            Assert.That(moved.Id, Is.EqualTo(state.Stages[0].Id));
            Assert.That(AggregationDocument.Json(moved, "trades")["$limit"], Is.EqualTo(new BsonInt32(7)));
            Assert.That(editor.Selected!.Id, Is.EqualTo(moved.Id));
            Assert.That(activator.Components.OfType<FormCodeEditor>().Last().Text.Trim(), Is.EqualTo("LIMIT 7"));
        });
    }

    [Test]
    public async Task PaletteCoversGrammarStagesAndInsertsLosslesslyInBothSyntaxes()
    {
        var palette = (Dictionary<string, string>)typeof(AggregationEditor).GetField("Palette", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        var operators = palette.Values.Select(source => BsonDocument.Parse(source).GetElement(0).Name).ToHashSet();
        var keywords = palette.Keys.Select(name => name.Split(' ')[0]).ToHashSet();
        Assert.That(keywords, Is.SupersetOf(AfhStageCatalog.AllStageKeywords));
        Assert.That(palette.Keys, Is.SupersetOf(AstStageRawBody.Keywords.Values));
        Assert.That(operators, Is.SupersetOf(AstStageStructured.StageNames));
        Assert.That(operators, Is.SupersetOf(new[]
        {
            "$match", "$bucket", "$bucketAuto", "$facet", "$addFields", "$set", "$project", "$group", "$sort",
            "$lookup", "$unwind", "$replaceRoot", "$replaceWith", "$limit", "$skip", "$sample", "$count", "$sortByCount", "$redact", "$unset"
        }));
        var activator = new CapturingActivator();
        await using var services = Services(activator);
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync<AggregationEditor>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Value"] = new AggregationEditorState { Collection = "trades" }
            }));
            var editor = activator.Components.OfType<AggregationEditor>().Single();
            foreach (var syntax in new[] { AggregationSyntax.Afh, AggregationSyntax.Json })
            {
                await Invoke(editor, "SetSyntax", syntax);
                foreach (var (name, source) in palette)
                {
                    var expected = BsonDocument.Parse(source);
                    var operation = expected.GetElement(0).Name;
                    var prototype = AggregationDocument.Create(source, AggregationSyntax.Json);
                    var presented = AggregationDocument.Text(prototype, syntax, "trades");
                    Assert.That(AggregationDocument.Json(AggregationDocument.Create(presented, syntax), "trades"), Is.EqualTo(expected), name + " / " + syntax);
                    if (name != "DO / raw JSON") Assert.That(presented, Does.Not.StartWith("DO "), name + " should have native AFH presentation.");
                    var initial = operation switch
                    {
                        "$documents" => AggregationDocument.Read("""[{"$lookup":{"from":"collection","as":"joined","pipeline":[]}}]""", AggregationSyntax.Json, "trades"),
                        "$changeStreamSplitLargeEvent" => AggregationDocument.Read("""[{"$changeStream":{}}]""", AggregationSyntax.Json, "trades"),
                        _ => new AggregationEditorState { Collection = "trades" }
                    };
                    await editor.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?>
                    {
                        ["Value"] = initial
                    }));
                    await editor.Drop("", name, operation == "$documents" ? initial.Stages[0].Id : "",
                        operation == "$documents" ? "/$lookup/pipeline" : "", operation == "$changeStreamSplitLargeEvent" ? 1 : 0);
                    var session = (AggregationEditorSession)typeof(AggregationEditor).GetField("_session", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(editor)!;
                    if (operation is "$currentOp" or "$listSessions" or "$listLocalSessions" or "$listClusterCatalog" or "$listSampledQueries" or "$querySettings" or "$queryStats" or "$shardedDataDistribution")
                    {
                        Assert.That(session.Document.Stages, Is.Empty, name + " must not bypass the database-source requirement.");
                        Assert.That(typeof(AggregationEditor).GetField("_error", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(editor),
                            Does.Contain("requires a top-level database source"), name);
                        continue;
                    }
                    var inserted = operation == "$documents" ? session.Document.Stages.Single().Pipelines["/$lookup/pipeline"].Single() : session.Document.Stages.Last();
                    var text = AggregationDocument.Text(inserted, syntax, "trades");
                    var restored = AggregationDocument.Create(text, syntax);
                    Assert.That(AggregationDocument.Json(restored, "trades"), Is.EqualTo(expected), name + " / " + syntax);
                }
            }
        });
    }

    [Test]
    public async Task PaletteGroupsAndDualNamesRemainSearchableAndReadOnly()
    {
        var activator = new CapturingActivator();
        await using var services = Services(activator);
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<AggregationEditor>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Value"] = AggregationDocument.Read("""[{"$graphLookup":{"from":"collection","as":"related","startWith":"$parentId","connectFromField":"parentId","connectToField":"_id"}}]""", AggregationSyntax.Json, "trades")
            }));
            var editor = activator.Components.OfType<AggregationEditor>().Single();
            var groups = ((string Category, string[] Stages)[])typeof(AggregationEditor).GetField("PaletteGroups", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
            var palette = (Dictionary<string, string>)typeof(AggregationEditor).GetField("Palette", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
            Assert.That(groups.SelectMany(group => group.Stages), Is.EquivalentTo(palette.Keys), "Each stage must belong to exactly one group.");
            var html = root.ToHtmlString();
            Assert.That(html, Does.Contain("Filter &amp; order").And.Contain("Shape &amp; calculate").And.Contain("Join &amp; branch"));
            Assert.That(html, Does.Contain("GRAPH JOIN</strong>").And.Contain("ae-json-name\">$graphLookup</code>"));
            var search = typeof(AggregationEditor).GetField("_search", BindingFlags.Instance | BindingFlags.NonPublic)!;
            search.SetValue(editor, "$vectorSearch");
            await editor.SetParametersAsync(ParameterView.Empty);
            html = root.ToHtmlString();
            Assert.That(html, Does.Contain("Search &amp; ranking").And.Contain("VECTOR SEARCH</strong>").And.Not.Contain("Filter &amp; order"));
            search.SetValue(editor, "Diagnostics");
            await editor.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?> { ["ReadOnly"] = true }));
            html = root.ToHtmlString();
            Assert.That(html, Does.Contain("INSPECT QUERY STATS</strong>").And.Contain("INSPECT LOCAL SESSIONS</strong>").And.Not.Contain("Search &amp; ranking"));
            Assert.That(System.Text.RegularExpressions.Regex.Matches(html, "<button[^>]*disabled[^>]*><strong[^>]*>INSPECT").Count,
                Is.EqualTo(AstStageRawBody.Keywords.Values.Count(name => name.StartsWith("INSPECT", StringComparison.Ordinal))));
            await editor.Drop("", "SAMPLE", "", "", 0);
            var session = (AggregationEditorSession)typeof(AggregationEditor).GetField("_session", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(editor)!;
            Assert.That(session.Document.Stages, Has.Count.EqualTo(1), "Read-only palette insertion remains blocked.");
        });
    }

    [Test]
    public async Task StageHelpExamplesAreValidInTheSelectedSyntax()
    {
        var activator = new CapturingActivator();
        await using var services = Services(activator);
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync<AggregationEditor>(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Value"] = new AggregationEditorState { Collection = "trades" } }));
            var editor = activator.Components.OfType<AggregationEditor>().Single();
            var palette = (Dictionary<string, string>)typeof(AggregationEditor).GetField("Palette", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
            var helpMethod = typeof(AggregationEditor).GetMethod("SyntaxHelp", BindingFlags.Instance | BindingFlags.NonPublic)!;
            foreach (var syntax in new[] { AggregationSyntax.Afh, AggregationSyntax.Json })
            {
                await Invoke(editor, "SetSyntax", syntax);
                foreach (var source in palette.Values)
                {
                    var help = ((string Description, string Example))helpMethod.Invoke(editor, [AggregationDocument.Create(source, AggregationSyntax.Json)])!;
                    var template = syntax == AggregationSyntax.Afh
                        ? AggregationTemplate.Afh("""FROM "trades" PIPELINE { """ + help.Example + " }")
                        : AggregationTemplate.Json("[" + help.Example + "]");
                    var result = syntax == AggregationSyntax.Afh
                        ? LanguageParser.ParseScriptToAST(template.ParsingSource).AsJson()!.ToJsonString()
                        : template.ParsingSource;
                    var pipeline = BsonSerializer.Deserialize<BsonArray>(result);
                    Assert.That(pipeline, Has.Count.EqualTo(1), help.Example);
                    Assert.That(pipeline[0].AsBsonDocument.GetElement(0).Name, Is.EqualTo(BsonDocument.Parse(source).GetElement(0).Name),
                        "Help must describe the selected stage, not a generic WHERE/DO or a different alias: " + help.Example);
                }
            }
        });
    }

    [Test]
    public async Task ApplyingAfhStageSourcePreservesDisabledNestedStages()
    {
        var state = AggregationDocument.Read("""[{"$lookup":{"from":"other","as":"joined","pipeline":[{"$limit":3}]}}]""", AggregationSyntax.Json, "trades");
        var stage = state.Stages[0];
        stage.Pipelines["/$lookup/pipeline"][0].Enabled = false;
        var activator = new CapturingActivator();
        await using var services = Services(activator);
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        AggregationEditorStage? replacement = null;
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync<AggregationStageSource>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Stage"] = stage, ["Collection"] = "trades", ["Syntax"] = AggregationSyntax.Afh,
                ["Changed"] = EventCallback.Factory.Create<AggregationEditorStage>(this, value => replacement = value)
            }));
            var inspector = activator.Components.OfType<AggregationStageSource>().Single();
            var field = typeof(AggregationStageSource).GetField("_source", BindingFlags.NonPublic | BindingFlags.Instance)!;
            await activator.Components.OfType<FormCodeEditor>().Single().UpdateScriptField(
                ((string)field.GetValue(inspector)!).Replace("joined", "renamed"));
            await inspector.ApplyPending();
        });
        Assert.That(replacement!.Syntax, Is.EqualTo(AggregationSyntax.Afh));
        Assert.That(replacement.Pipelines["/$lookup/pipeline"][0].Enabled, Is.False);
        Assert.That(replacement.Pipelines["/$lookup/pipeline"][0].Id, Is.EqualTo(stage.Pipelines["/$lookup/pipeline"][0].Id));
        Assert.That(AggregationDocument.Json(replacement, "trades")["$lookup"]["as"].AsString, Is.EqualTo("renamed"));
    }

    [TestCase("invalid")]
    [TestCase("1, extra: 2")]
    public async Task InvalidNumericEditsAreReportedWithoutChangingTheExpression(string input)
    {
        var activator = new CapturingActivator();
        await using var services = Services(activator);
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var changed = false;
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync<AggregationExpressionEditor>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Value"] = new BsonInt32(2),
                ["Changed"] = EventCallback.Factory.Create<BsonValue>(this, _ => changed = true)
            }));
            var editor = activator.Components.OfType<AggregationExpressionEditor>().Single();
            await Invoke(editor, "SetScalar", new ChangeEventArgs { Value = input });
            Assert.That(typeof(AggregationExpressionEditor).GetField("_error", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(editor), Is.Not.Null);
        });
        Assert.That(changed, Is.False);
    }

    [Test]
    public async Task DialogUsesAnIsolatedDraftAndRetainsUndoAcrossModeSwitches()
    {
        const string text = """[{"$limit":3}]""";
        var state = AggregationDocument.Read(text, AggregationSyntax.Json, "trades");
        var activator = new CapturingActivator();
        await using var services = Services(activator);
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync<AggregationEditorDialog>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Text"] = text, ["Syntax"] = AggregationSyntax.Json, ["Collection"] = "trades", ["State"] = state
            }));
            var dialog = activator.Components.OfType<AggregationEditorDialog>().Single();
            var editor = activator.Components.OfType<AggregationEditor>().Single();
            await Invoke(editor, "Toggle", state.Stages[0].Id);
            Assert.That(state.Stages[0].Enabled, Is.True, "Unapplied dialog edits must not mutate persisted state.");
            await Invoke(dialog, "Switch");
            await dialog.SetParametersAsync(ParameterView.Empty);
            await Invoke(dialog, "Switch");
            await dialog.SetParametersAsync(ParameterView.Empty);
            Assert.That(activator.Components.OfType<AggregationEditor>().Count(), Is.EqualTo(1));
            await Invoke(editor, "Undo");
            var draft = (AggregationEditorState)typeof(AggregationEditorDialog).GetField("_draft", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(dialog)!;
            Assert.That(draft.Stages[0].Enabled, Is.True);
            Assert.That(draft, Is.Not.SameAs(state));
        });
    }

    [TestCase("apply", AggregationSyntax.Json, AggregationSyntax.Json)]
    [TestCase("apply", AggregationSyntax.Afh, AggregationSyntax.Json)]
    [TestCase("apply", AggregationSyntax.Json, AggregationSyntax.Afh)]
    [TestCase("apply", AggregationSyntax.Afh, AggregationSyntax.Afh)]
    [TestCase("no-edit", AggregationSyntax.Afh, AggregationSyntax.Json)]
    [TestCase("cancel", AggregationSyntax.Afh, AggregationSyntax.Json)]
    [TestCase("stale", AggregationSyntax.Afh, AggregationSyntax.Json)]
    public async Task PivotAppliesOnlyConfirmedDraftsToTheUnchangedSelection(string action, AggregationSyntax syntax, AggregationSyntax initial)
    {
        var original = AggregationDocument.Read(action == "no-edit" ? VegaPivotTemplate : """[{"$limit":3}]""", AggregationSyntax.Json, "trades");
        AggregationDocument.Export(original, initial, true);
        var originalText = original.ExportedText;
        var originalType = initial == AggregationSyntax.Afh ? PivotTypeEnum.AggregationForHumans : PivotTypeEnum.CustomQuery;
        var pivot = new PivotDefinition { PivotType = originalType, CustomQuery = original.ExportedText, CustomQueryEditorState = original };
        var pending = new TaskCompletionSource<ModalResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var reference = new Mock<IModalReference>();
        reference.SetupGet(r => r.Result).Returns(pending.Task);
        var modal = new Mock<IModalService>();
        ModalParameters? parameters = null;
        modal.Setup(m => m.Show<AggregationEditorDialog>(It.IsAny<string>(), It.IsAny<ModalParameters>(), It.IsAny<ModalOptions>()))
            .Callback<string, ModalParameters, ModalOptions>((_, value, _) => parameters = value).Returns(reference.Object);
        var message = new Mock<IModalReference>();
        message.SetupGet(r => r.Result).Returns(Task.FromResult(ModalResult.Ok()));
        modal.Setup(m => m.Show<MessageBoxExceptionComponent>(It.IsAny<string>(), It.IsAny<ModalParameters>(), It.IsAny<ModalOptions>())).Returns(message.Object);
        var activator = new CapturingActivator();
        await using var services = Services(activator);
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        Task? opening = null;
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync<PivotQueryComponent>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Pivot"] = pivot, ["Collection"] = "Forge: trades"
            }));
            var component = activator.Components.OfType<PivotQueryComponent>().Single();
            component.Modal = modal.Object;
            opening = Invoke(component, "OpenVisualEditor");
        });
        Assert.That(parameters!.Get<AggregationEditorState>("State"), Is.Not.SameAs(original));
        var edited = AggregationDocument.Read("""[{"$limit":2}]""", AggregationSyntax.Json, "trades");
        if (action == "no-edit")
        {
            await renderer.Dispatcher.InvokeAsync(async () =>
            {
                await renderer.RenderComponentAsync<AggregationEditorDialog>(ParameterView.FromDictionary(new Dictionary<string, object?>
                {
                    ["Text"] = pivot.CustomQuery, ["Syntax"] = initial, ["Collection"] = "trades", ["State"] = original
                }));
                var dialog = activator.Components.OfType<AggregationEditorDialog>().Single();
                edited = (AggregationEditorState)typeof(AggregationEditorDialog)
                    .GetMethod("PrepareResult", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(dialog, null)!;
            });
            Assert.That(edited.Syntax, Is.EqualTo(AggregationSyntax.Afh));
        }
        else AggregationDocument.Export(edited, syntax, true);
        var expectedText = edited.ExportedText;
        if (action == "stale") pivot.CustomQuery = "newer-text";
        pending.SetResult(action == "cancel" ? ModalResult.Cancel() : ModalResult.Ok(edited));
        await opening!;
        var applied = action is "apply" or "no-edit";
        Assert.That(pivot.CustomQuery, Is.EqualTo(applied ? expectedText : action == "stale" ? "newer-text" : original.ExportedText));
        Assert.That(pivot.CustomQueryEditorState, applied ? Is.Not.SameAs(original) : Is.SameAs(original));
        Assert.That(pivot.PivotType, Is.EqualTo(applied
            ? syntax == AggregationSyntax.Afh ? PivotTypeEnum.AggregationForHumans : PivotTypeEnum.CustomQuery
            : originalType));
        if (applied)
        {
            Assert.That(pivot.CustomQueryEditorState!.Syntax, Is.EqualTo(syntax));
            Assert.That(pivot.CustomQueryEditorState.ExportedText, Is.EqualTo(pivot.CustomQuery));
        }
        if (action == "no-edit")
        {
            Assert.That(AggregationDocument.Placeholders(pivot.CustomQuery), Is.EquivalentTo(new[] { "KEYS", "EXTRA_FILTER" }));
            foreach (var keys in new string[][] { [], ["Desk", "Trade.Book"] })
            {
                pivot.KeyFields = keys;
                pivot.Filter = keys.Length == 0 ? "" : """{"Desk":"FX"}""";
                var expected = BsonSerializer.Deserialize<BsonArray>(pivot.ResolveJsonQueryTemplate(VegaPivotTemplate, null, []));
                var template = AggregationTemplate.Afh(pivot.CustomQuery);
                var actual = BsonSerializer.Deserialize<BsonArray>(template.Resolve(
                    LanguageParser.ParseScriptToAST(template.ParsingSource).AsJson()!,
                    token => JsonNode.Parse(pivot.ResolveJsonQueryTemplate(token, null, []))!).ToJsonString());
                Assert.That(actual, Has.Count.EqualTo(expected.Count));
                for (var i = 0; i < expected.Count; i++)
                    Assert.That(NormalizeMatches(actual[i]), Is.EqualTo(NormalizeMatches(expected[i])), $"Vega stage {i + 1}");
            }
            Assert.That(original.ExportedText, Is.EqualTo(originalText));
        }
    }

    [TestCase(0)]
    [TestCase(2)]
    [NonParallelizable]
    public async Task VegaTemplateSurvivesRepeatedJsonAndAfhRoundTripsAndExecution(int keyCount)
    {
        var pivot = new PivotDefinition
        {
            KeyFields = new[] { "Desk", "Trade.Book" }.Take(keyCount).ToArray(),
            Filter = keyCount == 0 ? "" : """{"Desk":"FX"}"""
        };
        var expected = BsonSerializer.Deserialize<BsonArray>(pivot.ResolveJsonQueryTemplate(VegaPivotTemplate, null, []));
        var provider = new MongoDbDataSource(
            new MongoDbConfigRecord { MongoDbUrl = "mongodb://localhost", MongoDbDatabase = "test" }, new(), null);
        var source = VegaPivotTemplate;
        for (var round = 0; round < 8; round++)
        {
            var syntax = round % 2 == 0 ? AggregationSyntax.Json : AggregationSyntax.Afh;
            var target = syntax == AggregationSyntax.Json ? AggregationSyntax.Afh : AggregationSyntax.Json;
            var state = AggregationDocument.Read(source, syntax, "PnL");
            source = AggregationDocument.Export(AggregationDocument.Format(state, target), target);
            pivot.CustomQuery = source;
            pivot.PivotType = target == AggregationSyntax.Afh ? PivotTypeEnum.AggregationForHumans : PivotTypeEnum.CustomQuery;
            var actual = BsonSerializer.Deserialize<BsonArray>(await provider.GetQueryTextAsync("PnL", pivot, null));
            Assert.That(actual, Has.Count.EqualTo(expected.Count), $"Round {round + 1}");
            for (var i = 0; i < expected.Count; i++)
                Assert.That(NormalizeMatches(actual[i]), Is.EqualTo(NormalizeMatches(expected[i])),
                    $"Round {round + 1}, Vega stage {i + 1}");
        }
    }

    private const string VegaPivotTemplate = """
        [
          {"$match":{"$and":[[EXTRA_FILTER]]}},
          {"$project":{"VegaDetails":{"$objectToArray":"$VegaDetails"},[KEYS]}},
          {"$unwind":{"path":"$VegaDetails"}},
          {"$project":{"Type":"$VegaDetails.k","Data":{"$objectToArray":"$VegaDetails.v"},[KEYS]}},
          {"$unwind":{"path":"$Data"}},
          {"$match":{"$or":[{"Type":"OpeningVega"},{"Type":"VegaImpact"},{"Type":"Vega2ndOrderImpact"}]}},
          {"$project":{"Type":1,"CcyPair":"$Data.v.CcyPair","Data":{"$objectToArray":"$Data.v.Data"},[KEYS]}},
          {"$unwind":{"path":"$Data","includeArrayIndex":"Order"}},
          {"$project":{"CcyPair":1,"Tenor":"$Data.k","Order":1,"Type":1,"Data":{"$objectToArray":"$Data.v"},[KEYS]}},
          {"$unwind":{"path":"$Data"}},
          {"$project":{"CcyPair":1,"Type":1,"Tenor":1,"Order":1,"Delta":"$Data.k","Value":"$Data.v",[KEYS]}},
          {"$match":{"$or":[{"Delta":"10RR"},{"Delta":"10FLY"},{"Delta":"25RR"},{"Delta":"25FLY"},
            {"Delta":"10C"},{"Delta":"10P"},{"Delta":"25C"},{"Delta":"25P"},{"Delta":"DN"}]}},
          {"$group":{"_id":{"CcyPair":"$CcyPair","Type":"$Type","Delta":"$Delta",[KEYS]},"Value":{"$sum":"$Value"}}},
          {"$addFields":{"_id.Value":"$Value"}},
          {"$replaceRoot":{"newRoot":"$_id"}},
          {"$group":{"_id":{"CcyPair":"$CcyPair",[KEYS]},
            "Items":{"$addToSet":{"Name":{"$concat":["$Delta"," ","$Type"]},"Value":"$Value"}}}},
          {"$project":{"_id":1,"tmp":{"$arrayToObject":{"$zip":{"inputs":["$Items.Name","$Items.Value"]}}}}},
          {"$addFields":{"tmp._id":"$_id"}},
          {"$replaceRoot":{"newRoot":"$tmp"}},
          {"$match":{"$and":[{"DN OpeningVega":{"$ne":null}},{"DN OpeningVega":{"$ne":null}}]}},
          {"$replaceWith":{
            "_id":"$_id",
            "DN OpeningVega":"$DN OpeningVega",
            "10RR OpeningVega":"$10RR OpeningVega",
            "25RR OpeningVega":"$25RR OpeningVega",
            "10FLY OpeningVega":"$10FLY OpeningVega",
            "25FLY OpeningVega":"$25FLY OpeningVega",
            "25P OpeningVega":"$25P OpeningVega",
            "10P OpeningVega":"$10P OpeningVega",
            "10C OpeningVega":"$10C OpeningVega",
            "25C OpeningVega":"$25C OpeningVega",
            "DN VegaImpact":"$DN VegaImpact",
            "10RR VegaImpact":"$10RR VegaImpact",
            "25RR VegaImpact":"$25RR VegaImpact",
            "10FLY VegaImpact":"$10FLY VegaImpact",
            "25FLY VegaImpact":"$25FLY VegaImpact",
            "25P VegaImpact":"$25P VegaImpact",
            "10P VegaImpact":"$10P VegaImpact",
            "10C VegaImpact":"$10C VegaImpact",
            "25C VegaImpact":"$25C VegaImpact",
            "DN Vega2ndOrderImpact":"$DN Vega2ndOrderImpact",
            "10RR Vega2ndOrderImpact":"$10RR Vega2ndOrderImpact",
            "25RR Vega2ndOrderImpact":"$25RR Vega2ndOrderImpact",
            "10FLY Vega2ndOrderImpact":"$10FLY Vega2ndOrderImpact",
            "25FLY Vega2ndOrderImpact":"$25FLY Vega2ndOrderImpact",
            "25P Vega2ndOrderImpact":"$25P Vega2ndOrderImpact",
            "10P Vega2ndOrderImpact":"$10P Vega2ndOrderImpact",
            "10C Vega2ndOrderImpact":"$10C Vega2ndOrderImpact",
            "25C Vega2ndOrderImpact":"$25C Vega2ndOrderImpact"
          }},
          {"$sort":{"_id.CcyPair":1}}
        ]
        """;

    // Native predicates normalize conjunctions and scalar equality, not arbitrary pipeline data.
    private static BsonDocument NormalizeMatches(BsonValue node)
    {
        var stage = node.AsBsonDocument.DeepClone().AsBsonDocument;
        if (stage.TryGetValue("$match", out var predicate)) stage["$match"] = NormalizePredicate(predicate.AsBsonDocument);
        if (stage.GetValue("$facet", BsonNull.Value) is BsonDocument facet)
            foreach (var branch in facet.ToArray()) facet[branch.Name] = new BsonArray(branch.Value.AsBsonArray.Select(NormalizeMatches));
        foreach (var operation in new[] { "$lookup", "$unionWith" })
            if (stage.GetValue(operation, BsonNull.Value) is BsonDocument body && body.TryGetValue("pipeline", out var pipeline))
                body["pipeline"] = new BsonArray(pipeline.AsBsonArray.Select(NormalizeMatches));
        return stage;
    }

    private static BsonDocument NormalizePredicate(BsonDocument predicate)
    {
        var clauses = new List<BsonDocument>();
        foreach (var field in predicate)
        {
            if (field.Name is "$and" or "$or")
                clauses.Add(Combine(field.Name, field.Value.AsBsonArray.Select(child => NormalizePredicate(child.AsBsonDocument))));
            else if (!field.Name.StartsWith('$') && field.Value is BsonDocument { ElementCount: > 0 } operations
                && operations.All(operation => operation.Name is "$eq" or "$ne" or "$gt" or "$gte" or "$lt" or "$lte" or "$exists"))
                clauses.AddRange(operations.Select(operation => new BsonDocument(field.Name,
                    operation.Name == "$eq" ? operation.Value : new BsonDocument(operation.Name, operation.Value))));
            else clauses.Add(new BsonDocument(field));
        }
        return Combine("$and", clauses);

        static BsonDocument Combine(string operation, IEnumerable<BsonDocument> operands)
        {
            var children = operands.SelectMany(child => child.ElementCount == 1 && child.Contains(operation)
                ? child[operation].AsBsonArray.Select(value => value.AsBsonDocument) : [child]).ToArray();
            return children.Length switch
            {
                0 => new BsonDocument(),
                1 => children[0],
                _ => new BsonDocument(operation, new BsonArray(children))
            };
        }
    }

    private static Task Invoke(object component, string method, params object[] arguments)
        => component.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(component, arguments) as Task ?? Task.CompletedTask;

    private static ServiceProvider Services(CapturingActivator activator) => new ServiceCollection().AddLogging()
        .AddSingleton<IComponentActivator>(activator).AddSingleton<IJSRuntime, TestJavaScript>().BuildServiceProvider();

    private sealed class CapturingActivator : IComponentActivator
    {
        public List<IComponent> Components { get; } = [];
        public IComponent CreateInstance(Type type)
        {
            var component = (IComponent)Activator.CreateInstance(type)!;
            Components.Add(component);
            return component;
        }
    }

    private sealed class TestJavaScript : IJSRuntime
    {
        public ValueTask<T> InvokeAsync<T>(string identifier, object?[]? args) => new(default(T)!);
        public ValueTask<T> InvokeAsync<T>(string identifier, CancellationToken token, object?[]? args) => new(default(T)!);
    }
}
