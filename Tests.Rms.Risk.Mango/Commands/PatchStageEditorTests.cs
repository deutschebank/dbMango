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
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using MongoDB.Bson;
using Moq;
using Rms.Risk.Mango.Components.Commands;
using Rms.Risk.Mango.Interfaces;
using Rms.Risk.Mango.Pivot.Core.MongoDb;
using Rms.Risk.Mango.Services;

namespace Tests.Rms.Risk.Mango.Commands;

[TestFixture]
internal class PatchStageEditorTests
{
    [Test]
    public void AvailableCommandsIncludeDocumentComponentAndGuidedCommandsWithoutDuplicateTimeseries()
    {
        var groups = CommandCatalog.GetAvailableCommands(includeDocuments: true);
        var all = groups.SelectMany(x => x.Commands).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(all.Any(x => x.Name == "Insert document" && x.MongoCommandName == "insert"), Is.True);
            Assert.That(all.Any(x => x.Name == "Update documents" && x.MongoCommandName == "update"), Is.True);
            Assert.That(all.Any(x => x.Name == "Delete document" && x.MongoCommandName == "delete"), Is.True);
            Assert.That(all.Any(x => x.Name == "Create index" && x.MongoCommandName == "createIndexes"), Is.True);
            Assert.That(all.Any(x => x.Name == "Create collection" && x.ControlType == typeof(CmdGuided)), Is.True);
            Assert.That(all.Count(x => x.Name == "Create timeseries"), Is.EqualTo(1));
        });
    }

    [TestCase("insert", true)]
    [TestCase("update", true)]
    [TestCase("delete", true)]
    [TestCase("ping", true)]
    [TestCase("createIndexes", false)]
    [TestCase("drop", false)]
    [TestCase(null, false)]
    public void IsCrudCommandNameClassifiesCrudAndReadOnlyCommands(string? commandName, bool expected)
    {
        Assert.That(CommandCatalog.IsCrudCommandName(commandName), Is.EqualTo(expected));
    }

    [TestCase(null, true)]
    [TestCase("", true)]
    [TestCase("{\n}", true)]
    [TestCase("{}", true)]
    [TestCase("{ \"ping\": 1 }", false)]
    [TestCase("{invalid", false)]
    public void IsEmptyStageTextDetectsBlankStagesOnly(string? text, bool expected)
    {
        Assert.That(CommandCatalog.IsEmptyStageText(text), Is.EqualTo(expected));
    }

    [Test]
    public async Task UnrecognizedStageTextFallsBackToRawJsonModeAndPreservesJson()
    {
        var stage = new StageRec { Text = "{ \"customUnsupportedCommand\" : 1 }" };
        var (activator, provider, renderer) = CreateRenderer();
        await using var _ = provider;
        await using var __ = renderer;

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var output = await renderer.RenderComponentAsync<PatchStageEditor>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Stage"] = stage,
                ["Collections"] = new[] { "trades" }
            }));

            var editor = activator.Components.OfType<PatchStageEditor>().Single();
            Assert.Multiple(() =>
            {
                Assert.That(GetSelectedCommand(editor), Is.EqualTo(CommandCatalog.RawJsonCommandKey));
                Assert.That(stage.Text, Is.EqualTo("{ \"customUnsupportedCommand\" : 1 }"));
                Assert.That(output.ToHtmlString(), Does.Contain("Raw JSON (enter manually)"));
            });
        });
    }

    [Test]
    public async Task SavedGuidedCommandIsDetectedAndHydratedOnLoad()
    {
        var savedJson = """
        {
          "create" : "orders",
          "capped" : true,
          "size" : 4096
        }
        """;
        var stage = new StageRec { Text = savedJson };
        var (activator, provider, renderer) = CreateRenderer();
        await using var _ = provider;
        await using var __ = renderer;

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var output = await renderer.RenderComponentAsync<PatchStageEditor>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Stage"] = stage,
                ["Collections"] = new[] { "trades" }
            }));

            var editor = activator.Components.OfType<PatchStageEditor>().Single();
            var doc = BsonDocument.Parse(stage.Text);
            Assert.Multiple(() =>
            {
                Assert.That(GetSelectedCommand(editor), Is.EqualTo("Create collection"));
                Assert.That(doc["create"].AsString, Is.EqualTo("orders"));
                Assert.That(doc["capped"].AsBoolean, Is.True);
                Assert.That(doc["size"].ToInt64(), Is.EqualTo(4096));
                Assert.That(output.ToHtmlString(), Does.Contain("Resulting command"));
            });
        });
    }

    [Test]
    public async Task SavedComponentCommandsAreDetectedAndHydratedOnLoad()
    {
        var savedUpdate = """
        {
          "update" : "positions",
          "updates" : [
            {
              "q" : { "_id" : "p1" },
              "u" : { "$set" : { "status" : "closed" } },
              "upsert" : false,
              "multi" : true
            }
          ],
          "ordered" : false,
          "bypassDocumentValidation" : false
        }
        """;
        var stage = new StageRec { Text = savedUpdate };
        var (activator, provider, renderer) = CreateRenderer();
        await using var _ = provider;
        await using var __ = renderer;

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync<PatchStageEditor>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Stage"] = stage,
                ["Collections"] = new[] { "trades", "positions" }
            }));

            var editor = activator.Components.OfType<PatchStageEditor>().Single();
            var doc = BsonDocument.Parse(stage.Text);
            Assert.Multiple(() =>
            {
                Assert.That(GetSelectedCommand(editor), Is.EqualTo("Update documents"));
                Assert.That(GetSelectedCollection(editor), Is.EqualTo("positions"));
                Assert.That(doc["update"].AsString, Is.EqualTo("positions"));
                Assert.That(doc["updates"][0]["q"]["_id"].AsString, Is.EqualTo("p1"));
                Assert.That(doc["updates"][0]["multi"].AsBoolean, Is.True);
            });
        });
    }

    [Test]
    public void TryDetectCommandHandlesTimeseriesIndexesNamespacesAndUnsupportedOptions()
    {
        var all = CommandCatalog.GetAvailableCommands(includeDocuments: true).SelectMany(x => x.Commands).ToList();

        var timeseries = CommandCatalog.TryDetectCommand(
            """{ "create": "metrics", "timeseries": { "timeField": "ts", "metaField": "meta" } }""", all);
        var createIndex = CommandCatalog.TryDetectCommand(
            """{ "createIndexes": "trades", "indexes": [ { "key": { "desk": 1 }, "name": "desk_1", "unique": true } ] }""", all);
        var rename = CommandCatalog.TryDetectCommand(
            """{ "renameCollection": "db.oldColl", "to": "db.newColl" }""", all);
        var getParam = CommandCatalog.TryDetectCommand(
            """{ "getParameter": 1, "quiet": 1 }""", all);
        var multiInsert = CommandCatalog.TryDetectCommand(
            """{ "insert": "trades", "documents": [ { "_id": 1 }, { "_id": 2 } ] }""", all);
        var extraOption = CommandCatalog.TryDetectCommand(
            """{ "create": "orders", "unknownCustomOption": true }""", all);

        Assert.Multiple(() =>
        {
            Assert.That(timeseries?.Descriptor.Name, Is.EqualTo("Create timeseries"));
            Assert.That(timeseries?.InitialValues?["timeField"], Is.EqualTo("ts"));
            Assert.That(timeseries?.InitialValues?["metaField"], Is.EqualTo("meta"));

            Assert.That(createIndex?.Descriptor.Name, Is.EqualTo("Create index"));
            Assert.That(createIndex?.Collection, Is.EqualTo("trades"));

            Assert.That(rename?.Descriptor.Name, Is.EqualTo("Rename collection"));
            Assert.That(rename?.Collection, Is.EqualTo("oldColl"));
            Assert.That(rename?.InitialValues?["to"], Is.EqualTo("db.newColl"));

            Assert.That(getParam?.Descriptor.Name, Is.EqualTo("Read server parameter"));
            Assert.That(getParam?.InitialValues?["parameter"], Is.EqualTo("quiet"));

            Assert.That(multiInsert, Is.Null, "Multi-document insert cannot be edited losslessly by single-doc UI.");
            Assert.That(extraOption, Is.Null, "Unknown options must fall back to Raw JSON.");
        });
    }

    [Test]
    public async Task BlankStageStartsInCommandSelectionModeAndGeneratesCommandFromGuidedUi()
    {
        var stage = new StageRec();
        var (activator, provider, renderer) = CreateRenderer();
        await using var _ = provider;
        await using var __ = renderer;

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var output = await renderer.RenderComponentAsync<PatchStageEditor>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Stage"] = stage,
                ["Collections"] = new[] { "trades" }
            }));

            var editor = activator.Components.OfType<PatchStageEditor>().Single();
            Assert.That(GetSelectedCommand(editor), Is.EqualTo(""));
            Assert.That(output.ToHtmlString(), Does.Contain("Select a command from the list above"));

            SetSelectedCommand(editor, "Create collection");
            await Task.Yield();

            var guided = activator.Components.OfType<CmdGuided>().Single();
            var definition = CommandCatalog.Guided.Single(x => x.Title == "Create collection");
            var change = typeof(CmdGuided).GetMethod("Change", BindingFlags.Instance | BindingFlags.NonPublic)!;
            change.Invoke(guided, [definition.Inputs.Single(x => x.Key == "name"), "orders"]);
            await Task.Yield();

            Assert.That(BsonDocument.Parse(stage.Text)["create"].AsString, Is.EqualTo("orders"));

            change.Invoke(guided, [definition.Inputs.Single(x => x.Key == "size"), "-5"]);
            await Task.Yield();
            Assert.That(stage.Text, Is.Empty, "Invalid draft must not retain previous valid command JSON.");

            change.Invoke(guided, [definition.Inputs.Single(x => x.Key == "size"), ""]);
            await Task.Yield();
            Assert.That(BsonDocument.Parse(stage.Text)["create"].AsString, Is.EqualTo("orders"));

            SetSelectedCommand(editor, CommandCatalog.RawJsonCommandKey);
            await Task.Yield();
            Assert.That(BsonDocument.Parse(stage.Text)["create"].AsString, Is.EqualTo("orders"),
                "Switching to Raw JSON should preserve the generated command for manual tweaking.");
        });
    }

    [Test]
    public async Task ComponentCommandGeneratesResultingJsonAndRespectsCrudFilter()
    {
        var stage = new StageRec();
        var (activator, provider, renderer) = CreateRenderer();
        await using var _ = provider;
        await using var __ = renderer;

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var output = await renderer.RenderComponentAsync<PatchStageEditor>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Stage"] = stage,
                ["Collections"] = new[] { "trades" },
                ["OnlyCrudCommands"] = true
            }));

            var html = output.ToHtmlString();
            Assert.Multiple(() =>
            {
                Assert.That(html, Does.Contain("Insert document (insert)"));
                Assert.That(html, Does.Contain("Raw JSON (enter manually)"));
                Assert.That(html, Does.Not.Contain("Create index (createIndexes)"));
            });

            var editor = activator.Components.OfType<PatchStageEditor>().Single();
            SetSelectedCommand(editor, "Update documents");
            await Task.Yield();

            var doc = BsonDocument.Parse(stage.Text);
            Assert.That(doc["update"].AsString, Is.EqualTo("trades"));
        });
    }

    [Test]
    public async Task TogglingOnlyCrudCommandsPreservesSelectedOptionForListIndexes()
    {
        var stage = new StageRec { Text = """{ "listIndexes" : "PnL" }""" };
        var (activator, provider, renderer) = CreateRenderer();
        await using var _ = provider;
        await using var __ = renderer;

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var crudOn = await renderer.RenderComponentAsync<PatchStageEditor>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Stage"] = stage,
                ["Collections"] = new[] { "PnL" },
                ["OnlyCrudCommands"] = true
            }));

            var editor = activator.Components.OfType<PatchStageEditor>().Single();
            var crudOnHtml = crudOn.ToHtmlString();
            Assert.Multiple(() =>
            {
                Assert.That(GetSelectedCommand(editor), Is.EqualTo("List indexes"));
                Assert.That(crudOnHtml, Does.Contain("""value="List indexes" """));
                Assert.That(crudOnHtml, Does.Match("""<option value="List indexes"[^>]*\bselected\b[^>]*>List indexes \(listIndexes\)</option>"""));
            });

            var crudOff = await renderer.RenderComponentAsync<PatchStageEditor>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Stage"] = stage,
                ["Collections"] = new[] { "PnL" },
                ["OnlyCrudCommands"] = false
            }));

            var crudOffHtml = crudOff.ToHtmlString();
            Assert.Multiple(() =>
            {
                Assert.That(GetSelectedCommand(editor), Is.EqualTo("List indexes"));
                Assert.That(crudOffHtml, Does.Contain("""value="List indexes" """));
                Assert.That(crudOffHtml, Does.Match("""<option value="List indexes"[^>]*\bselected\b[^>]*>List indexes \(listIndexes\)</option>"""));
            });
        });
    }

    private static (CapturingActivator Activator, ServiceProvider Provider, HtmlRenderer Renderer) CreateRenderer()
    {
        var session = new Mock<IUserSession>();
        session.SetupGet(x => x.DatabaseInstance).Returns("db");
        session.SetupGet(x => x.DatabaseConfig).Returns(new MongoDbConfigRecord { MongoDbDatabase = "db" });
        var activator = new CapturingActivator();
        var provider = new ServiceCollection()
            .AddLogging()
            .AddSingleton(session.Object)
            .AddSingleton(Mock.Of<IJSRuntime>())
            .AddSingleton<IComponentActivator>(activator)
            .BuildServiceProvider();
        var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());
        return (activator, provider, renderer);
    }

    private static string GetSelectedCommand(PatchStageEditor editor) =>
        (string)typeof(PatchStageEditor)
            .GetProperty("SelectedCommand", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(editor)!;

    private static string GetSelectedCollection(PatchStageEditor editor) =>
        (string)typeof(PatchStageEditor)
            .GetProperty("SelectedCollection", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(editor)!;

    private static void SetSelectedCommand(PatchStageEditor editor, string value)
    {
        typeof(PatchStageEditor)
            .GetProperty("SelectedCommand", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(editor, value);
        typeof(ComponentBase)
            .GetMethod("StateHasChanged", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(editor, null);
    }

    private sealed class CapturingActivator : IComponentActivator
    {
        internal List<IComponent> Components { get; } = [];

        public IComponent CreateInstance(Type componentType)
        {
            var component = (IComponent)Activator.CreateInstance(componentType)!;
            Components.Add(component);
            return component;
        }
    }
}
