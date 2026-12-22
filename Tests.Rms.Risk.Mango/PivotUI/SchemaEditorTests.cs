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
using System.Reflection;
using System.Text.Json;
using Blazored.Modal;
using Blazored.Modal.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using MongoDB.Bson;
using Moq;
using Rms.Risk.Mango.Pivot.UI.SchemaEditor;
using Rms.Risk.Mango.Services;
using Rms.Risk.Mango.Shared;
using Rms.Risk.Mango.Pivot.UI.Forms;
using Rms.Risk.Mango.Pivot.UI.Controls;

namespace Tests.Rms.Risk.Mango.PivotUI;

[TestFixture]
internal class SchemaEditorTests
{
    [Test]
    public void SourceRangesDisambiguateRepeatedKeysAndHandlePointerEscapesUnicodeAndArrays()
    {
        var session = new SchemaEditorSession();
        session.Replace(new BsonDocument
        {
            ["description"] = "\u96ea\U0001f600\u2028",
            ["properties"] = new BsonDocument
            {
                ["left"] = BsonDocument.Parse("""{"properties":{"same":{"bsonType":"string"}}}"""),
                ["quote\"\\tag"] = new BsonDocument(),
                ["\u96ea/a~"] = BsonDocument.Parse("""{"properties":{"same":{"enum":["x","y"]}}}""")
            }
        });
        var editorText = session.Text.Replace("\r\n", "\n").Replace('\r', '\n');
        var pointer = "/properties/" + SchemaEditorSession.Escape("\u96ea/a~") + "/properties/same";
        var range = session.SourceRange(pointer);
        Assert.That(range.Start, Is.EqualTo(editorText.LastIndexOf("\"same\"", StringComparison.Ordinal)));
        Assert.That(editorText.Substring(range.Start, range.Length), Is.EqualTo("\"same\""));
        range = session.SourceRange("/properties/quote\"\\tag");
        using (var key = JsonDocument.Parse(editorText.Substring(range.Start, range.Length)))
            Assert.That(key.RootElement.GetString(), Is.EqualTo("quote\"\\tag"));
        range = session.SourceRange(pointer + "/enum/1");
        Assert.That(editorText.Substring(range.Start, range.Length), Is.EqualTo("\"y\""));
        session.InputErrors["/other"] = "Unfinished input";
        Assert.That(session.SourceRange(pointer + "/enum/1"), Is.EqualTo(range));
        Assert.Throws<FormatException>(() => session.SourceRange(pointer + "/missing"));
        session.Text = "{";
        Assert.Throws<InvalidOperationException>(() => session.SourceRange(pointer));
    }

    [Test]
    public void SourceRoundTripPreservesAllKeywordsAndExactBsonValues()
    {
        var schema = BsonDocument.Parse("""
            {
              "bsonType":"object", "type":"object", "title":"Trade", "description":"Schema",
              "properties":{"amount":{"bsonType":["decimal","long"],"minimum":{"$numberDecimal":"0.000000000000000001"},
                "maximum":{"$numberLong":"9007199254740993"},"exclusiveMinimum":true,"exclusiveMaximum":false,
                "multipleOf":{"$numberDecimal":"0.01"}}},
              "required":["amount"],"additionalProperties":false,"minProperties":1,"maxProperties":5,
              "patternProperties":{"^tag":{"bsonType":"string","minLength":1,"maxLength":40,"pattern":"^a"}},
              "dependencies":{"amount":["currency"],"legs":{"required":["amount"]}},
              "allOf":[{}],"anyOf":[{}],"oneOf":[{}],"not":{"bsonType":"null"},
              "items":[{"bsonType":"string"},{}],"additionalItems":false,
              "minItems":1,"maxItems":4,"uniqueItems":true,
              "enum":[{"$oid":"507f1f77bcf86cd799439011"},{"$date":{"$numberLong":"0"}},{"$binary":{"base64":"AQI=","subType":"00"}}]
            }
            """);
        var session = new SchemaEditorSession();
        session.Replace(schema);
        session.Text = SchemaEditorSession.Format(schema);
        session.ApplyText();
        Assert.That(session.Snapshot, Is.EqualTo(schema));
        Assert.That(SchemaKeywords.CheckNative(schema), Is.Empty);
        Assert.That(session.Snapshot["properties"]["amount"]["maximum"].BsonType, Is.EqualTo(BsonType.Int64));
        Assert.That(session.Snapshot["properties"]["amount"]["minimum"].BsonType, Is.EqualTo(BsonType.Decimal128));
    }

    [Test]
    public void InvalidOrDuplicateSourceKeepsLastValidModelAndPendingDraft()
    {
        var session = new SchemaEditorSession();
        session.Replace(new BsonDocument("bsonType", "objectId"));
        var previous = session.Snapshot;
        session.Text = """{"bsonType":"long","bsonType":"decimal"}""";
        Assert.Throws<FormatException>(session.ApplyText);
        Assert.That(session.Snapshot, Is.EqualTo(previous));
        Assert.That(session.HasPendingText, Is.True);
        Assert.Throws<InvalidOperationException>(session.EnsureReady);
        Assert.Throws<InvalidOperationException>(() => session.Edit("", _ => new BsonDocument()));
        session.Text = """{"properties":""";
        Assert.That(() => session.ApplyText(), Throws.InstanceOf<JsonException>());
        Assert.That(session.Snapshot, Is.EqualTo(previous));
        session.DiscardText();
        session.EnsureReady();
    }

    [TestCase('\u00e9', 1_000_000)]
    [TestCase('x', 1_999_980)]
    public void SourceSizeBudgetIncludesUtf8AndCanonicalExport(char value, int count)
    {
        var session = new SchemaEditorSession();
        session.Text = "{\"description\":\"" + new string(value, count) + "\"}";
        Assert.Throws<FormatException>(session.ApplyText);
        Assert.That(session.Snapshot.ElementCount, Is.Zero);
        Assert.That(session.HasPendingText, Is.True);
    }

    [Test]
    public void UnknownImportsAndUnconstrainedNodesArePreservedButNotSilentlyExportedAsNative()
    {
        var schema = BsonDocument.Parse("""{"$defs":{"x":{"const":1}},"properties":{"x":{"$ref":"#/$defs/x","format":"custom"},"any":{}}}""");
        var session = new SchemaEditorSession();
        session.Replace(schema);
        session.Edit("/properties/any", _ => new BsonDocument("description", "Any value"));
        var result = session.Snapshot;
        Assert.That(result["$defs"], Is.EqualTo(schema["$defs"]));
        Assert.That(result["properties"]["x"], Is.EqualTo(schema["properties"]["x"]));
        Assert.That(result["properties"]["any"].AsBsonDocument.Contains("bsonType"), Is.False);
        Assert.That(SchemaKeywords.CheckNative(result), Is.Not.Empty);
    }

    [Test]
    public void EscapedPathsAndHistoryDoNotConfuseDottedOrDollarFieldNames()
    {
        var session = new SchemaEditorSession();
        session.Replace(BsonDocument.Parse("""{"properties":{"a/b~c.$":{"bsonType":"long"}}}"""));
        var pointer = "/properties/" + SchemaEditorSession.Escape("a/b~c.$") + "/bsonType";
        session.Edit(pointer, _ => new BsonArray { "long", "null" });
        Assert.That(session.At(pointer).AsBsonArray, Is.EqualTo(new BsonArray { "long", "null" }));
        session.Undo();
        Assert.That(session.At(pointer).AsString, Is.EqualTo("long"));
        session.Redo();
        Assert.That(session.At(pointer).IsBsonArray, Is.True);
        var detached = session.Snapshot;
        detached.Clear();
        Assert.That(session.Snapshot.ElementCount, Is.EqualTo(1));
    }

    [Test]
    public void ReadingOneFieldDoesNotCloneThousandsOfUnrelatedFields()
    {
        var session = new SchemaEditorSession();
        session.Replace(new BsonDocument("properties", new BsonDocument(Enumerable.Range(0, 5000)
            .Select(i => new BsonElement("field" + i, new BsonDocument("bsonType", "long"))))));
        const string pointer = "/properties/field2500/bsonType";
        _ = session.At(pointer);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++) _ = session.At(pointer);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.LessThan(256_000));
        var detached = session.At("/properties/field2500").AsBsonDocument;
        detached["bsonType"] = "string";
        Assert.That(session.At(pointer).AsString, Is.EqualTo("long"));
    }

    [Test]
    public void RenameUpdatesRequiredAndDirectDependenciesAndCanBeUndone()
    {
        var session = new SchemaEditorSession();
        var original = BsonDocument.Parse("""{"properties":{"old":{"bsonType":"long"}},"required":["old"],"dependencies":{"old":["other"],"other":["old"]}}""");
        session.Replace(original);
        session.RenameProperty("/properties", "old", "new/name");
        var result = session.Snapshot;
        Assert.That(result["properties"].AsBsonDocument.Contains("new/name"), Is.True);
        Assert.That(result["required"][0].AsString, Is.EqualTo("new/name"));
        Assert.That(result["dependencies"]["other"][0].AsString, Is.EqualTo("new/name"));
        Assert.That(result["dependencies"].AsBsonDocument.Contains("new/name"), Is.True);
        session.Undo();
        Assert.That(session.Snapshot, Is.EqualTo(original));
    }

    [Test]
    public void InvalidVisualInputPreventsSaveAndExplicitReplacementIsRecoverable()
    {
        var session = new SchemaEditorSession();
        session.Replace(BsonDocument.Parse("""{"properties":{"x":{"bsonType":"object","properties":{"a":{}}}}}"""));
        var original = session.Snapshot;
        session.InputErrors["/properties/x"] = "Bad input";
        Assert.Throws<InvalidOperationException>(session.EnsureReady);
        session.ClearErrors("/properties/x");
        session.Edit("/properties/x", _ => new BsonDocument("bsonType", "string"));
        session.Undo();
        Assert.That(session.Snapshot, Is.EqualTo(original));
    }

    [TestCase("long")]
    [TestCase("decimal")]
    [TestCase("date")]
    [TestCase("objectId")]
    [TestCase("javascriptWithScope")]
    [TestCase("dbPointer")]
    public void BsonSchemaTypeIsNotConfusedWithItsLiteralEncoding(string type)
    {
        var schema = new BsonDocument("bsonType", type);
        Assert.That(SchemaEditorSession.Parse(SchemaEditorSession.Format(schema)), Is.EqualTo(schema));
        Assert.That(SchemaKeywords.CheckNative(schema), Is.Empty);
    }

    [TestCase("""{"exclusiveMinimum":0}""")]
    [TestCase("""{"bsonType":"integer"}""")]
    [TestCase("""{"oneOf":[]}""")]
    [TestCase("""{"properties":{"x":false}}""")]
    [TestCase("""{"dependencies":{"a":["b","b"]}}""")]
    [TestCase("""{"not":{"$ref":"#"}}""")]
    public void IncompatibleNativeElementsAreDiagnosed(string source)
        => Assert.That(SchemaKeywords.CheckNative(BsonDocument.Parse(source)), Is.Not.Empty);

    [TestCase("DateTime")]
    [TestCase("ObjectId")]
    [TestCase("Timestamp")]
    [TestCase("Binary")]
    [TestCase("RegularExpression")]
    [TestCase("JavaScript")]
    [TestCase("JavaScriptWithScope")]
    [TestCase("Symbol")]
    public void SpecialLiteralsRoundTripThroughStructuredParts(string kind)
    {
        var value = SchemaLiteral.Create(kind);
        Assert.That(SchemaLiteral.FromParts(value, SchemaLiteral.Parts(value)), Is.EqualTo(value));
    }

    [Test]
    public void ExactScalarEditingDoesNotRoundInt64OrDecimal()
    {
        Assert.That(SchemaLiteral.ParseScalar(new BsonInt64(0), "9007199254740993").AsInt64, Is.EqualTo(9007199254740993L));
        Assert.That(SchemaLiteral.ParseScalar(new BsonDecimal128(0), "1.000000000000000001").AsDecimal128.ToString(), Is.EqualTo("1.000000000000000001"));
        Assert.Throws<FormatException>(() => SchemaLiteral.ParseScalar(new BsonInt64(0), "1.2"));
    }

    [Test]
    public async Task GuiOffersEveryNativeElementWithoutRequiringSourceEditing()
    {
        var activator = new Capture();
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IComponentActivator>(activator)
            .AddSingleton(Mock.Of<IJSRuntime>()).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var session = new SchemaEditorSession();
            var root = await renderer.RenderComponentAsync<Host>(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Session"] = session }));
            var editor = activator.Components.OfType<SchemaValueEditor>().Single();
            foreach (var keyword in SchemaKeywords.Roles.Keys)
            {
                Assert.That(root.ToHtmlString(), Does.Contain($">{keyword}</option>"));
                Set(editor, "_name", keyword);
                await Invoke(editor, "AddProperty");
                Assert.That(session.Snapshot.Contains(keyword), Is.True, keyword);
            }
            Assert.That(session.Snapshot.ElementCount, Is.EqualTo(SchemaKeywords.Roles.Count));
            Assert.That(session.InputErrors, Is.Empty);
        });
    }

    [Test]
    public async Task TypeGuiAddsAlternativeTypesAndKeepsInvalidInputVisible()
    {
        var activator = new Capture();
        var session = new SchemaEditorSession();
        session.Replace(new BsonDocument("bsonType", "decimal"));
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IComponentActivator>(activator).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<Host>(ParameterView.FromDictionary(new Dictionary<string, object?>
            { ["Session"] = session, ["Path"] = "/bsonType", ["Role"] = "BsonTypes" }));
            var editor = activator.Components.OfType<SchemaValueEditor>().Single();
            await Invoke(editor, "ToggleType", "long", true);
            Assert.That(session.Snapshot["bsonType"].AsBsonArray, Is.EqualTo(new BsonArray { "decimal", "long" }));
            Assert.That(root.ToHtmlString(), Does.Contain("dbPointer").And.Contain("timestamp"));
            await Invoke(editor, "ToggleType", "decimal", false);
            await Invoke(editor, "ToggleType", "long", false);
            Assert.That(session.InputErrors.ContainsKey("/bsonType"), Is.True);
            Assert.That(session.Snapshot["bsonType"].AsString, Is.EqualTo("long"));
        });
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task ArrayStructuralChangesCannotDiscardInvalidSiblingDrafts(bool move)
    {
        var activator = new Capture();
        var session = new SchemaEditorSession();
        session.Replace(BsonDocument.Parse("""{"enum":[1,2]}"""));
        var original = session.Snapshot;
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IComponentActivator>(activator).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync<Host>(ParameterView.FromDictionary(new Dictionary<string, object?>
            { ["Session"] = session, ["Path"] = "/enum" }));
            var editor = activator.Components.OfType<SchemaValueEditor>().Single();
            session.InputErrors["/enum/1"] = "Invalid number";
            await Invoke(editor, move ? "Move" : "RemoveItem", move ? [0, 1] : [0]);
            Assert.That(session.Snapshot, Is.EqualTo(original));
            Assert.That(session.InputErrors.ContainsKey("/enum/1"), Is.True);
            Assert.Throws<InvalidOperationException>(session.EnsureReady);
        });
    }

    [Test]
    public async Task InvalidLiteralPartsSurviveRerenderAndEditsToOtherParts()
    {
        var activator = new Capture();
        var session = new SchemaEditorSession();
        session.Replace(new BsonDocument("enum", new BsonArray { new BsonBinaryData(new byte[] { 1, 2 }) }));
        var original = session.Snapshot;
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IComponentActivator>(activator).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync<Host>(ParameterView.FromDictionary(new Dictionary<string, object?>
            { ["Session"] = session, ["Path"] = "/enum/0" }));
            var editor = activator.Components.OfType<SchemaValueEditor>().Single(x => x.Path == "/enum/0");
            var parts = SchemaLiteral.Parts(session.At("/enum/0"));
            parts["$binary"]["base64"] = "invalid base64";
            await Invoke(editor, "SetParts", parts);
            await activator.Components.OfType<Host>().Single().SetParametersAsync(ParameterView.Empty);
            var retained = activator.Components.OfType<SchemaValueEditor>().Single(x => x.Path == "/enum/0/$literal").Value.DeepClone();
            Assert.That(retained["$binary"]["base64"].AsString, Is.EqualTo("invalid base64"));
            retained["$binary"]["subType"] = "80";
            await Invoke(editor, "SetParts", retained);
            Assert.That(session.Snapshot, Is.EqualTo(original));
            Assert.That(session.InputErrors.ContainsKey("/enum/0"), Is.True);
        });
    }

    [Test]
    public async Task ReopeningAnObjectAndUndoingItsMapConversionRestoreTheReviewQueue()
    {
        var profile = new SchemaDiscovery(enumLimit: 0);
        await profile.Run(Documents(), null, CancellationToken.None);
        var model = new SchemaDiscoveryReviewModel(profile.Root);
        model.MarkReviewed([""], true);
        var session = new SchemaEditorSession();
        session.Replace(model.Proposal());
        var confirmation = new TaskCompletionSource<ModalResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var modal = MapConfirmation(confirmation.Task);
        var activator = new Capture();
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IComponentActivator>(activator)
            .AddSingleton(Mock.Of<IJSRuntime>()).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<SchemaDiscoveryReview>(ParameterView.FromDictionary(new Dictionary<string, object?>
            { ["Model"] = model, ["Session"] = session }));
            var review = activator.Components.OfType<SchemaDiscoveryReview>().Single();
            review.Modal = modal.Object;
            await Invoke(review, "Select", "/properties/TD", true);
            await Invoke(review, "Reopen");
            Assert.That(model.IsComplete(model.Field("/properties/TD")), Is.False);
            Assert.That(model.IsComplete(model.Field("/properties/TD/properties/CP")), Is.False);
            Assert.That(model.IsComplete(model.Field("/properties/SystemId")), Is.True);
            var action = Enum.Parse(typeof(SchemaDiscoveryReview).GetNestedType("ReviewAction", BindingFlags.NonPublic)!, "Map");
            await Invoke(review, "Apply", action, new[] { "/properties/TD" });
            var opening = Invoke(review, "ConfirmMaps", [new[] { "/properties/TD/additionalProperties" }]);
            Assert.That(opening.IsCompleted, Is.False);
            await Invoke(review, "ConfirmMaps", [new[] { "/properties/TD/additionalProperties" }]);
            Assert.That(modal.Invocations, Has.Count.EqualTo(1));
            await review.SetParametersAsync(ParameterView.Empty);
            Assert.That(root.ToHtmlString(), Does.Not.Contain("role=\"alertdialog\""));
            session.Undo();
            await review.SetParametersAsync(ParameterView.Empty);
            var restored = session.Snapshot;
            confirmation.SetResult(ModalResult.Ok(true));
            await opening;
            await review.SetParametersAsync(ParameterView.Empty);
            Assert.That(session.Snapshot, Is.EqualTo(restored));
            Assert.That(root.ToHtmlString(), Does.Contain("context changed while confirmation was open"));
            Assert.That(model.IsComplete(model.Field("/properties/TD")), Is.False);
        });

        static async IAsyncEnumerable<BsonDocument> Documents()
        {
            await Task.Yield();
            yield return BsonDocument.Parse("""{"SystemId":1,"TD":{"CP":{"flag":true}}}""");
        }
    }

    [Test]
    public async Task DiscoverySearchRetainsTheEnteredFilterAcrossRenders()
    {
        var profile = new SchemaDiscovery(enumLimit: 0);
        await profile.Run(Documents(), null, CancellationToken.None);
        var activator = new Capture();
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IComponentActivator>(activator)
            .AddSingleton(Mock.Of<IJSRuntime>()).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<SchemaDiscoveryReview>(ParameterView.FromDictionary(new Dictionary<string, object?>
            { ["Model"] = new SchemaDiscoveryReviewModel(profile.Root), ["Session"] = new SchemaEditorSession() }));
            var review = activator.Components.OfType<SchemaDiscoveryReview>().Single();
            await review.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Search"] = "alpha" }));
            await review.SetParametersAsync(ParameterView.Empty);
            Assert.That(VisibleTreePaths(review), Does.Contain("/alpha").And.Not.Contain("/beta"));
            await review.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Search"] = "" }));
            await review.SetParametersAsync(ParameterView.Empty);
            Assert.That(VisibleTreePaths(review), Does.Contain("/beta"));
        });
        static async IAsyncEnumerable<BsonDocument> Documents()
        {
            await Task.Yield();
            yield return BsonDocument.Parse("""{"alpha":1,"beta":2}""");
        }
    }

    [TestCase("Required", true)]
    [TestCase("Required", false)]
    [TestCase("Optional", true)]
    [TestCase("Optional", false)]
    public async Task HoverActionsKeepTheGroupOnlyWhenTheHoveredNodeIsSelected(string action, bool hoveredSelected)
    {
        var profile = new SchemaDiscovery(enumLimit: 0);
        await profile.Run(Documents(), null, CancellationToken.None);
        var model = new SchemaDiscoveryReviewModel(profile.Root);
        model.MarkReviewed(["/properties/c"]);
        var session = new SchemaEditorSession();
        var schema = model.Proposal();
        if (action == "Optional")
            schema["required"] = new BsonArray { "a", "b", "c" };
        session.Replace(schema);
        var original = session.Snapshot;
        var activator = new Capture();
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IComponentActivator>(activator)
            .AddSingleton(Mock.Of<IJSRuntime>()).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<SchemaDiscoveryReview>(ParameterView.FromDictionary(new Dictionary<string, object?>
            { ["Model"] = model, ["Session"] = session }));
            var review = activator.Components.OfType<SchemaDiscoveryReview>().Single();
            Assert.That(VisibleTreePaths(review), Does.Contain("/c"));
            await review.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?> { ["ShowProcessed"] = false }));
            Assert.That(VisibleTreePaths(review), Does.Not.Contain("/c"));
            await review.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?> { ["ShowProcessed"] = true }));
            await Invoke(review, "Select", "/properties/a", true);
            await Invoke(review, "Select", "/properties/b", true);
            var actionType = typeof(SchemaDiscoveryReview).GetNestedType("ReviewAction", BindingFlags.NonPublic)!;
            await Invoke(review, "ApplyHover", Enum.Parse(actionType, action), hoveredSelected ? "/properties/a" : "/properties/c");
            var groupRequired = action == "Required" ? hoveredSelected : !hoveredSelected;
            Assert.That(session.Snapshot["required"].AsBsonArray.Select(x => x.AsString),
                Is.EquivalentTo(groupRequired ? new[] { "a", "b" } : new[] { "c" }));
            await review.SetParametersAsync(ParameterView.Empty);
            var html = root.ToHtmlString();
            Assert.That(html.Contains("/a</code>", StringComparison.Ordinal), Is.EqualTo(hoveredSelected));
            Assert.That(html.Contains("/b</code>", StringComparison.Ordinal), Is.EqualTo(hoveredSelected));
            Assert.That(html.Contains("/c</code>", StringComparison.Ordinal), Is.EqualTo(!hoveredSelected));
            session.Undo();
            Assert.That(session.Snapshot, Is.EqualTo(original), "The complete hover action is one Undo step.");
        });
        static async IAsyncEnumerable<BsonDocument> Documents()
        {
            await Task.Yield();
            yield return BsonDocument.Parse("""{"a":1,"b":2,"c":3}""");
        }
    }

    [TestCase(true, true)]
    [TestCase(false, true)]
    [TestCase(true, false)]
    [TestCase(false, false)]
    public async Task HoverAnyKeepsTheGroupOnlyWhenTheHoveredNodeIsSelected(bool hoveredSelected, bool confirmed)
    {
        var profile = new SchemaDiscovery(enumLimit: 0);
        await profile.Run(Documents(), null, CancellationToken.None);
        var model = new SchemaDiscoveryReviewModel(profile.Root);
        var session = new SchemaEditorSession();
        var modal = MapConfirmation(Task.FromResult(confirmed ? ModalResult.Ok(true) : ModalResult.Cancel()));
        var activator = new Capture();
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IComponentActivator>(activator)
            .AddSingleton(Mock.Of<IJSRuntime>()).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync<SchemaDiscoveryReview>(ParameterView.FromDictionary(new Dictionary<string, object?>
            { ["Model"] = model, ["Session"] = session }));
            var review = activator.Components.OfType<SchemaDiscoveryReview>().Single();
            review.Modal = modal.Object;
            await Invoke(review, "Select", "/properties/left/properties/x", true);
            await Invoke(review, "Select", "/properties/right/properties/y", true);
            await Invoke(review, "ConfirmHoverMaps", hoveredSelected ? "/properties/left/properties/x" : "/properties/other/properties/z");
            Assert.That(modal.Invocations, Has.Count.EqualTo(1));
            Assert.That(modal.Invocations[0].Arguments[0], Is.EqualTo("Any tag \u2192 *"));
            var parameters = (ModalParameters)modal.Invocations[0].Arguments[1]!;
            Assert.That(parameters.Get<string>(nameof(MessageBoxKeyValueComponent.OkButtonName)),
                Is.EqualTo($"Apply to {(hoveredSelected ? 2 : 1)} object/field(s)"));
            if (!confirmed)
            {
                Assert.That(session.Snapshot.ElementCount, Is.Zero);
                Assert.That(session.CanUndo, Is.False);
                return;
            }

            var schema = session.Snapshot;
            var properties = schema["properties"].AsBsonDocument;
            Assert.That(properties.Names, Is.EquivalentTo(hoveredSelected ? new[] { "left", "right" } : new[] { "other" }));
            foreach (var property in properties)
                Assert.That(property.Value.AsBsonDocument.Contains("additionalProperties"), Is.True);
            Assert.That(schema.Contains("additionalProperties"), Is.False);
            session.Undo();
            Assert.That(session.Snapshot.ElementCount, Is.Zero);
        });
        static async IAsyncEnumerable<BsonDocument> Documents()
        {
            await Task.Yield();
            yield return BsonDocument.Parse("""{"left":{"x":{"value":true}},"right":{"y":{"value":false}},"other":{"z":1}}""");
        }
    }

    [Test]
    public async Task MapConfirmationEncodesFieldPathsAndKeepsCancellationNonMutating()
    {
        var profile = new SchemaDiscovery(enumLimit: 0);
        await profile.Run(Documents(), null, CancellationToken.None);
        var session = new SchemaEditorSession();
        var modal = MapConfirmation(Task.FromResult(ModalResult.Cancel()));
        var activator = new Capture();
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IComponentActivator>(activator)
            .AddSingleton(Mock.Of<IJSRuntime>()).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync<SchemaDiscoveryReview>(ParameterView.FromDictionary(new Dictionary<string, object?>
            { ["Model"] = new SchemaDiscoveryReviewModel(profile.Root), ["Session"] = session }));
            var review = activator.Components.OfType<SchemaDiscoveryReview>().Single();
            review.Modal = modal.Object;
            await Invoke(review, "ConfirmMaps", [new[] { "/properties/<desk>" }]);
            var parameters = (ModalParameters)modal.Invocations.Single().Arguments[1]!;
            var text = parameters.Get<string>(nameof(MessageBoxKeyValueComponent.Text));
            Assert.That(text, Does.Contain("/&lt;desk&gt;").And.Not.Contain("/<desk>"));
            Assert.That(text, Does.Contain("Existing rules on the replaced keys are removed").And.Contain("No document data changes"));
            Assert.That(session.Snapshot.ElementCount, Is.Zero);
            Assert.That(session.CanUndo, Is.False);
        });

        static async IAsyncEnumerable<BsonDocument> Documents()
        {
            await Task.Yield();
            yield return BsonDocument.Parse("""{"<desk>":{"x":1}}""");
        }
    }

    [TestCase("objects", "/outer/inner")]
    [TestCase("arrays", "/outer/items")]
    [TestCase("values", "/outer/inner/amount")]
    [TestCase("all", "/outer/inner/amount")]
    public async Task FilteredTreesAllowExpansionAndCollapseUntilTheFilterChanges(string kind, string nestedPath)
    {
        var profile = new SchemaDiscovery(enumLimit: 0);
        await profile.Run(Documents(), null, CancellationToken.None);
        var activator = new Capture();
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IComponentActivator>(activator)
            .AddSingleton(Mock.Of<IJSRuntime>()).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync<SchemaDiscoveryReview>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Model"] = new SchemaDiscoveryReviewModel(profile.Root), ["Session"] = new SchemaEditorSession(),
                ["Kind"] = kind, ["Search"] = kind == "all" ? "amount" : ""
            }));
            var review = activator.Components.OfType<SchemaDiscoveryReview>().Single();
            Assert.That(VisibleTreePaths(review), Does.Contain(nestedPath));

            await Invoke(review, "CollapseAll");
            await review.SetParametersAsync(ParameterView.Empty);
            Assert.That(VisibleTreePaths(review), Does.Not.Contain(nestedPath));
            await Invoke(review, "ExpandAll");
            await review.SetParametersAsync(ParameterView.Empty);
            Assert.That(VisibleTreePaths(review), Does.Contain(nestedPath));

            await Invoke(review, "Toggle", "/properties/outer");
            await review.SetParametersAsync(ParameterView.Empty);
            Assert.That(VisibleTreePaths(review), Does.Not.Contain(nestedPath));
            await Invoke(review, "Toggle", "/properties/outer");
            Assert.That(VisibleTreePaths(review), Does.Contain(nestedPath));

            await Invoke(review, "CollapseAll");
            await review.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Search"] = "outer" }));
            Assert.That(VisibleTreePaths(review), Does.Contain(nestedPath));
            await Invoke(review, "CollapseAll");
            await review.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?>
            { ["Model"] = new SchemaDiscoveryReviewModel(profile.Root) }));
            Assert.That(VisibleTreePaths(review), Does.Contain(nestedPath));
        });

        static async IAsyncEnumerable<BsonDocument> Documents()
        {
            await Task.Yield();
            yield return BsonDocument.Parse("""{"id":1,"outer":{"inner":{"amount":2},"items":[{"value":3}]}}""");
        }
    }

    [Test]
    public async Task TopLevelValuesExcludeNestedValuesAndBulkActionsOnlyAffectDirectFields()
    {
        var profile = new SchemaDiscovery(enumLimit: 0);
        await profile.Run(Documents(), null, CancellationToken.None);
        var session = new SchemaEditorSession();
        var activator = new Capture();
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IComponentActivator>(activator)
            .AddSingleton(Mock.Of<IJSRuntime>()).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync<SchemaDiscoveryReview>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Model"] = new SchemaDiscoveryReviewModel(profile.Root), ["Session"] = session, ["Kind"] = "values"
            }));
            var review = activator.Components.OfType<SchemaDiscoveryReview>().Single();
            Assert.That(VisibleTreePaths(review), Does.Contain("/nested/count").And.Contain("/array/[]/count"));

            await review.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Kind"] = "top-values" }));
            await Invoke(review, "ExpandAll");
            Assert.That(VisibleTreePaths(review), Is.EquivalentTo(new[] { "$", "/count", "/empty", "/title" }));
            await review.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Search"] = "count" }));
            Assert.That(VisibleTreePaths(review), Is.EquivalentTo(new[] { "$", "/count" }));
            await review.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Search"] = "" }));

            await Invoke(review, "SelectMatching", new ChangeEventArgs { Value = true });
            var actionType = typeof(SchemaDiscoveryReview).GetNestedType("ReviewAction", BindingFlags.NonPublic)!;
            await Invoke(review, "Apply", Enum.Parse(actionType, "Required"), null!);
            Assert.That(session.Snapshot["required"].AsBsonArray, Is.EquivalentTo(new BsonArray { "count", "empty", "title" }));
            Assert.That(session.Snapshot["properties"].AsBsonDocument.Names, Is.EquivalentTo(new[] { "count", "empty", "title" }));
        });

        static async IAsyncEnumerable<BsonDocument> Documents()
        {
            await Task.Yield();
            yield return BsonDocument.Parse("""{"count":1,"title":"ok","empty":null,"nested":{"count":2},"array":[{"count":3}]}""");
        }
    }

    [Test]
    public async Task TreeExpansionAndSharedDetailsUseOneAtomicGroupEdit()
    {
        var profile = new SchemaDiscovery(enumLimit: 0);
        await profile.Run(Documents(), null, CancellationToken.None);
        var model = new SchemaDiscoveryReviewModel(profile.Root);
        var session = new SchemaEditorSession();
        var activator = new Capture();
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IComponentActivator>(activator)
            .AddSingleton(Mock.Of<IJSRuntime>()).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            string? revealed = null;
            var root = await renderer.RenderComponentAsync<SchemaDiscoveryReview>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Model"] = model, ["Session"] = session,
                ["NodeChanged"] = EventCallback.Factory.Create<string>(session, pointer => revealed = pointer)
            }));
            var review = activator.Components.OfType<SchemaDiscoveryReview>().Single();
            Assert.That(VisibleTreePaths(review), Does.Not.Contain("/TD/CP"));
            Set(review, "_search", " ");
            await review.SetParametersAsync(ParameterView.Empty);
            Assert.That(VisibleTreePaths(review), Does.Not.Contain("/TD/CP"));
            Set(review, "_search", "");
            await Invoke(review, "Toggle", "/properties/TD");
            await review.SetParametersAsync(ParameterView.Empty);
            Assert.That(VisibleTreePaths(review), Does.Contain("/TD/CP"));
            await Invoke(review, "Select", "/properties/SystemId", true);
            await Invoke(review, "Select", "/properties/OtherId", true);
            await review.SetParametersAsync(ParameterView.Empty);
            Assert.That(root.ToHtmlString().Split("role=\"dialog\"").Length - 1, Is.EqualTo(1));
            await Invoke(review, "EditDetails", BsonDocument.Parse("""{"bsonType":"long","minimum":1}"""));
            Assert.That(session.Snapshot["properties"]["SystemId"]["bsonType"].AsString, Is.EqualTo("long"));
            Assert.That(session.Snapshot["properties"]["OtherId"]["minimum"].AsInt32, Is.EqualTo(1));
            Assert.That(revealed, Is.AnyOf("/properties/SystemId", "/properties/OtherId"));
            session.Undo();
            Assert.That(session.Snapshot.ElementCount, Is.Zero);
        });
        static async IAsyncEnumerable<BsonDocument> Documents()
        {
            await Task.Yield();
            yield return BsonDocument.Parse("""{"SystemId":1,"OtherId":2,"TD":{"CP":"P"}}""");
        }
    }

    [Test]
    public async Task ExplicitJsonRevealTargetsTheHoveredNodeWithoutChangingSelectionOrSchema()
    {
        var profile = new SchemaDiscovery(enumLimit: 0);
        await profile.Run(Documents(), null, CancellationToken.None);
        var session = new SchemaEditorSession();
        session.Replace(BsonDocument.Parse("""{"properties":{"a":{"bsonType":"int"}}}"""));
        var activator = new Capture();
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IComponentActivator>(activator)
            .AddSingleton(Mock.Of<IJSRuntime>()).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var revealed = new List<string>();
            var root = await renderer.RenderComponentAsync<SchemaDiscoveryReview>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Model"] = new SchemaDiscoveryReviewModel(profile.Root), ["Session"] = session,
                ["RevealRequested"] = EventCallback.Factory.Create<string>(session, pointer =>
                {
                    session.SourceRange(pointer);
                    revealed.Add(pointer);
                })
            }));
            var review = activator.Components.OfType<SchemaDiscoveryReview>().Single();
            await Invoke(review, "SelectOnly", "/properties/b");
            var state = session.StateId;
            await Invoke(review, "RevealInJson", "/properties/a");
            Assert.That(revealed, Is.EqualTo(new[] { "/properties/a" }));
            await Invoke(review, "RevealInJson", "/properties/c");
            await review.SetParametersAsync(ParameterView.Empty);
            Assert.That(root.ToHtmlString(), Does.Contain("/c is not in the current schema."));
            Assert.That(revealed, Has.Count.EqualTo(1));
            session.Text = "{";
            foreach (var layout in new[] { 2, 3, 1 })
                await review.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Layout"] = layout }));
            await Invoke(review, "RevealInJson", "/properties/a");
            await review.SetParametersAsync(ParameterView.Empty);
            Assert.That(root.ToHtmlString(), Does.Contain("Validate pending JSON edits"));
            Assert.That(root.ToHtmlString(), Does.Contain("<code class=\"review-path\"").And.Contain("/b</code>"));
            Assert.That(revealed, Has.Count.EqualTo(1));
            Assert.That(session.StateId, Is.EqualTo(state));
            Assert.That(session.Text, Is.EqualTo("{"));
        });
        static async IAsyncEnumerable<BsonDocument> Documents()
        {
            await Task.Yield();
            yield return BsonDocument.Parse("""{"a":1,"b":2,"c":3}""");
        }
    }

    [Test]
    public async Task JsonRevealRepeatsForSuccessiveEditsAndResetsForAnotherCollection()
    {
        var session = new SchemaEditorSession();
        session.Replace(BsonDocument.Parse("""{"properties":{"id":{"bsonType":"long"}}}"""));
        var activator = new Capture();
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IComponentActivator>(activator)
            .AddSingleton(Mock.Of<IJSRuntime>()).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync<SchemaJsonEditor>(ParameterView.FromDictionary(new Dictionary<string, object?>
            { ["Session"] = session }));
            var json = activator.Components.OfType<SchemaJsonEditor>().Single();
            await json.RevealNode("/properties/id");
            var control = activator.Components.OfType<FormCodeEditor>().Single();
            var first = control.RevealRange!.Value;
            Assert.That(control.FocusOnReveal, Is.False);
            Assert.That(session.Text.Replace("\r\n", "\n").Replace('\r', '\n').Substring(first.Start, first.Length), Is.EqualTo("\"id\""));
            await json.RevealNode("/properties/id", true);
            Assert.That(control.FocusOnReveal, Is.True);
            await json.RevealNode("/properties/id");
            Assert.That(control.FocusOnReveal, Is.False);
            Assert.That(control.RevealRange!.Value.Request, Is.GreaterThan(first.Request));
            await json.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Session"] = new SchemaEditorSession() }));
            Assert.That(activator.Components.OfType<FormCodeEditor>().Last().RevealRange, Is.Null);
        });
    }

    [Test]
    public async Task HidingProcessedIncludesAuthoredFieldsAndRetainsParentsOfMissingDescendants()
    {
        var profile = new SchemaDiscovery(enumLimit: 0);
        await profile.Run(Documents(), null, CancellationToken.None);
        var model = new SchemaDiscoveryReviewModel(profile.Root);
        var session = new SchemaEditorSession();
        session.Replace(BsonDocument.Parse("""
            {"properties":{
                "done":{},
                "group":{"properties":{"done":{}}},
                "items":{"items":{"properties":{"done":{}}}}
            }}
            """));
        var activator = new Capture();
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IComponentActivator>(activator)
            .AddSingleton(Mock.Of<IJSRuntime>()).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync<SchemaDiscoveryReview>(ParameterView.FromDictionary(new Dictionary<string, object?>
            { ["Model"] = model, ["Session"] = session, ["ShowProcessed"] = false }));
            var review = activator.Components.OfType<SchemaDiscoveryReview>().Single();
            await Invoke(review, "ExpandAll");
            var pending = new[] { "$", "/group", "/group/new", "/items", "/items/[]", "/items/[]/new" };
            Assert.That(VisibleTreePaths(review), Is.EquivalentTo(pending));

            await review.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?> { ["ShowProcessed"] = true }));
            Assert.That(VisibleTreePaths(review), Does.Contain("/done").And.Contain("/group/done").And.Contain("/items/[]/done"));
            await review.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?> { ["ShowProcessed"] = false }));

            session.Text = model.Proposal().ToJson();
            session.ApplyText();
            await review.SetParametersAsync(ParameterView.Empty);
            Assert.That(VisibleTreePaths(review), Is.EqualTo(new[] { "$" }));
            session.Undo();
            await review.SetParametersAsync(ParameterView.Empty);
            Assert.That(VisibleTreePaths(review), Is.EquivalentTo(pending));
            session.Redo();
            await review.SetParametersAsync(ParameterView.Empty);
            Assert.That(VisibleTreePaths(review), Is.EqualTo(new[] { "$" }));
        });

        static async IAsyncEnumerable<BsonDocument> Documents()
        {
            await Task.Yield();
            yield return BsonDocument.Parse("""{"done":1,"group":{"done":1,"new":2},"items":[{"done":1,"new":2}]}""");
        }
    }

    [Test]
    public async Task SchemaMembershipBadgeTracksCommittedChangesAndHistoryRatherThanInferredDetails()
    {
        var profile = new SchemaDiscovery(enumLimit: 0);
        await profile.Run(Documents(), null, CancellationToken.None);
        var model = new SchemaDiscoveryReviewModel(profile.Root);
        var session = new SchemaEditorSession();
        var activator = new Capture();
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IComponentActivator>(activator)
            .AddSingleton(Mock.Of<IJSRuntime>()).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<SchemaDiscoveryReview>(ParameterView.FromDictionary(new Dictionary<string, object?>
            { ["Model"] = model, ["Session"] = session }));
            var review = activator.Components.OfType<SchemaDiscoveryReview>().Single();
            await SelectAndCheck(false);
            session.Text = """{"properties":{"SystemId":{}}}""";
            await SelectAndCheck(false);
            session.ApplyText();
            await SelectAndCheck(true);
            Assert.That(model.IsComplete(model.Field("/properties/SystemId")), Is.False);
            session.Undo();
            await SelectAndCheck(false);
            session.Redo();
            await SelectAndCheck(true);
            session.Replace(new BsonDocument());
            await SelectAndCheck(false);

            async Task SelectAndCheck(bool present)
            {
                await review.SetParametersAsync(ParameterView.Empty);
                await Invoke(review, "SelectOnly", "/properties/SystemId");
                await review.SetParametersAsync(ParameterView.Empty);
                Assert.That(root.ToHtmlString().Contains("class=\"review-authored\"", StringComparison.Ordinal), Is.EqualTo(present));
            }
        });
        static async IAsyncEnumerable<BsonDocument> Documents()
        {
            await Task.Yield();
            yield return BsonDocument.Parse("""{"SystemId":1}""");
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task HighlightedJsonControlPreservesInvalidDraftsExactBsonAndHistory(bool sharedFeedback)
    {
        var session = new SchemaEditorSession();
        var validationResults = new List<string?>();
        var activator = new Capture();
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IComponentActivator>(activator)
            .AddSingleton(Mock.Of<IJSRuntime>()).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<SchemaJsonEditor>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Session"] = session,
                ["Validated"] = sharedFeedback
                    ? EventCallback.Factory.Create<string?>(this, error => validationResults.Add(error))
                    : default
            }));
            var json = activator.Components.OfType<SchemaJsonEditor>().Single();
            var control = activator.Components.OfType<FormCodeEditor>().Single();
            var original = session.Text;
            await control.UpdateScriptField("{");
            await Invoke(json, "ApplyText");
            await json.SetParametersAsync(ParameterView.Empty);
            Assert.That(session.HasPendingText, Is.True);
            Assert.That(session.Snapshot.ElementCount, Is.Zero);
            Assert.That(root.ToHtmlString().Contains("role=\"alert\"", StringComparison.Ordinal), Is.EqualTo(!sharedFeedback));
            if (sharedFeedback) Assert.That(validationResults, Has.Count.EqualTo(1).And.All.Not.Null);
            await control.UpdateScriptField(original.ReplaceLineEndings("\n"));
            await json.SetParametersAsync(ParameterView.Empty);
            Assert.That(session.HasPendingText, Is.False);
            Assert.That(root.ToHtmlString(), Does.Not.Contain("role=\"alert\""));
            await control.UpdateScriptField("""{"minimum":{"$numberLong":"9007199254740993"}}""");
            await Invoke(json, "ApplyText");
            Assert.That(session.Snapshot["minimum"].AsInt64, Is.EqualTo(9007199254740993L));
            if (sharedFeedback)
            {
                Assert.That(validationResults, Has.Count.EqualTo(2));
                Assert.That(validationResults[^1], Is.Null);
                await Invoke(json, "ApplyText");
                Assert.That(validationResults, Has.Count.EqualTo(3), "Unchanged valid JSON also reports success.");
                Assert.That(validationResults[^1], Is.Null);
            }
            await control.UpdateScriptField(session.Text.ReplaceLineEndings("\n") + " ");
            Assert.That(session.HasPendingText, Is.True);
            await control.UpdateScriptField(SchemaEditorSession.Format(session.Snapshot).ReplaceLineEndings("\n"));
            Assert.That(session.HasPendingText, Is.False);
            session.EnsureReady();
            session.Undo();
            Assert.That(session.Snapshot.ElementCount, Is.Zero);
        });
    }

    private static string[] VisibleTreePaths(SchemaDiscoveryReview review) =>
        ((System.Collections.IEnumerable)typeof(SchemaDiscoveryReview).GetField("_visible", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(review)!)
        .Cast<object>().Select(x => ((SchemaDiscoveryField)x.GetType().GetProperty("Field")!.GetValue(x)!).DisplayPath).ToArray();

    private static Mock<IModalService> MapConfirmation(Task<ModalResult> result)
    {
        var reference = new Mock<IModalReference>();
        reference.SetupGet(x => x.Result).Returns(result);
        var modal = new Mock<IModalService>();
        modal.Setup(x => x.Show<MessageBoxKeyValueComponent>(It.IsAny<string>(), It.IsAny<ModalParameters>(), It.IsAny<ModalOptions>()))
            .Returns(reference.Object);
        return modal;
    }

    private static void Set(object target, string field, object value)
        => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(target, value);

    private static async Task Invoke(object target, string method, params object[] args)
    {
        var result = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(target, args);
        if (result is Task task) await task;
    }

    private sealed class Capture : IComponentActivator
    {
        public List<IComponent> Components { get; } = [];
        public IComponent CreateInstance(Type type)
        {
            var component = (IComponent)Activator.CreateInstance(type)!;
            Components.Add(component);
            return component;
        }
    }

    public sealed class Host : ComponentBase
    {
        [Parameter] public SchemaEditorSession Session { get; set; } = new();
        [Parameter] public string Path { get; set; } = "";
        [Parameter] public string Role { get; set; } = "Schema";
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<CascadingValue<SchemaEditorSession>>(0);
            builder.AddAttribute(1, "Value", Session);
            builder.AddAttribute(2, "ChildContent", (RenderFragment)(child =>
            {
                child.OpenComponent<SchemaValueEditor>(0);
                child.AddAttribute(1, "Value", Session.At(Path));
                child.AddAttribute(2, "Path", Path);
                child.AddAttribute(3, "Role", Role);
                child.AddAttribute(4, "Changed", EventCallback.Factory.Create<BsonValue>(this, value =>
                {
                    Session.Edit(Path, _ => value);
                    StateHasChanged();
                }));
                child.CloseComponent();
            }));
            builder.CloseComponent();
        }
    }
}
