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
 * Unless required by applicable law or agreed to in in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */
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
using MongoDB.Driver;
using Moq;
using Rms.Risk.Mango.Pivot.Core;
using Rms.Risk.Mango.Pivot.Core.Models;
using Rms.Risk.Mango.Pivot.Core.MongoDb;
using Rms.Risk.Mango.Pivot.UI.Controls;
using Rms.Risk.Mango.Pivot.UI.Pivot;
using Rms.Risk.Mango.Services;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
internal class PivotExplainTests
{
    [Test]
    public async Task ExplainOpensDialogWithSnapshotAndRoutesQueryToDataSource()
    {
        var modal = new Mock<IModalService>();
        var reference = new Mock<IModalReference>();
        reference.SetupGet(x => x.Result).Returns(Task.FromResult(ModalResult.Ok()));
        ModalParameters? parameters = null;
        modal.Setup(x => x.Show<MessageBoxQueryComponent>(It.IsAny<string>(), It.IsAny<ModalParameters>(), It.IsAny<ModalOptions>()))
            .Callback<string, ModalParameters, ModalOptions>((_, p, _) => parameters = p)
            .Returns(reference.Object);
        var source = new Mock<IPivotTableDataSource>();
        var plan = new BsonDocument("ok", 1);
        source.Setup(x => x.ExplainAsync("Forge: trades", "[]", It.IsAny<CancellationToken>())).ReturnsAsync(plan);
        var pivot = new PivotDefinition { Name = "original" };
        var filter = new FilterExpressionTree.ExpressionGroup();
        Func<string, PivotDefinition, FilterExpressionTree.ExpressionGroup?, CancellationToken, Task<string>> getQuery =
            (collection, definition, extraFilter, _) =>
            {
                Assert.That(collection, Is.EqualTo("Forge: trades"));
                Assert.That(definition.Name, Is.EqualTo("original"));
                Assert.That(extraFilter, Is.Not.SameAs(filter));
                return Task.FromResult("[]");
            };
        var component = new PivotQueryComponent { Modal = modal.Object };
        ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            ["Pivot"] = pivot,
            ["PivotService"] = source.Object,
            ["Collection"] = "Forge: trades",
            ["ExtraFilter"] = filter,
            ["GetQueryText"] = getQuery
        }).SetParameterProperties(component);

        await (Task)typeof(PivotQueryComponent).GetMethod("Explain", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(component, null)!;
        pivot.Name = "changed";

        Assert.That(parameters, Is.Not.Null);
        var query = await parameters!.Get<Func<CancellationToken, Task<string>>>("LoadQuery")(CancellationToken.None);
        var result = await parameters.Get<Func<string, CancellationToken, Task<BsonDocument>>>("ExplainQuery")(query, CancellationToken.None);
        Assert.That(result, Is.SameAs(plan));
        source.Verify(x => x.ExplainAsync("Forge: trades", "[]", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task ExplainLoadsQueryFromDataSourceWhenNoProviderIsSupplied()
    {
        var modal = new Mock<IModalService>();
        var reference = new Mock<IModalReference>();
        reference.SetupGet(x => x.Result).Returns(Task.FromResult(ModalResult.Ok()));
        ModalParameters? parameters = null;
        modal.Setup(x => x.Show<MessageBoxQueryComponent>(It.IsAny<string>(), It.IsAny<ModalParameters>(), It.IsAny<ModalOptions>()))
            .Callback<string, ModalParameters, ModalOptions>((_, p, _) => parameters = p)
            .Returns(reference.Object);
        var source = new Mock<IPivotTableDataSource>();
        source.Setup(x => x.GetQueryTextAsync("Forge: trades", It.IsAny<PivotDefinition>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync("[]");
        var component = new PivotQueryComponent { Modal = modal.Object };
        ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            ["Pivot"] = new PivotDefinition(),
            ["PivotService"] = source.Object,
            ["Collection"] = "Forge: trades"
        }).SetParameterProperties(component);

        await (Task)typeof(PivotQueryComponent).GetMethod("Explain", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(component, null)!;
        var query = await parameters!.Get<Func<CancellationToken, Task<string>>>("LoadQuery")(CancellationToken.None);
        Assert.That(query, Is.EqualTo("[]"));
        source.Verify(x => x.GetQueryTextAsync("Forge: trades", It.IsAny<PivotDefinition>(), null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task ProxyRoutesExplainToUnprefixedMongoCollection()
    {
        var source = new Mock<IPivotTableDataSource>();
        var plan = new BsonDocument("ok", 1);
        source.Setup(x => x.ExplainAsync("trades", "[]", It.IsAny<CancellationToken>())).ReturnsAsync(plan);
        var proxy = new MongoDbOnlyProxyDataSource(source.Object);

        Assert.That(await proxy.ExplainAsync("Forge: trades", "[]"), Is.SameAs(plan));
        source.Verify(x => x.ExplainAsync("trades", "[]", It.IsAny<CancellationToken>()), Times.Once);
        await Assert.ThrowsAsync<NotSupportedException>(async () => await proxy.ExplainAsync("BFG: trades", "[]"));
    }

    [Test]
    public async Task MongoExplainUsesExactPipelineAndExecutionStats()
    {
        var db = new Mock<IMongoDatabase>();
        BsonDocument? command = null;
        var response = new BsonDocument("ok", 1);
        db.Setup(x => x.RunCommandAsync(It.IsAny<Command<BsonDocument>>(), It.IsAny<ReadPreference>(), It.IsAny<CancellationToken>()))
            .Callback<Command<BsonDocument>, ReadPreference, CancellationToken>((cmd, _, _) => command = cmd.Render(BsonSerializer.SerializerRegistry).Document)
            .ReturnsAsync(response);
        var source = new MongoDbDataSource(new MongoDbConfigRecord { MongoDbUrl = "mongodb://localhost", MongoDbDatabase = "test" },
            new MongoDbSettings(), "test");
        typeof(MongoDbDataSource).GetField("_database", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(source, db.Object);
        const string pipeline = "[{\"$match\":{\"status\":\"active\"}}]";

        Assert.That(await source.ExplainAsync("trade\"data", pipeline), Is.SameAs(response));
        Assert.That(command!["verbosity"].AsString, Is.EqualTo("executionStats"));
        var aggregate = command["explain"].AsBsonDocument;
        Assert.That(aggregate["aggregate"].AsString, Is.EqualTo("trade\"data"));
        Assert.That(aggregate["pipeline"].AsBsonArray, Is.EqualTo(BsonSerializer.Deserialize<BsonArray>(pipeline)));
        Assert.That(aggregate["cursor"].AsBsonDocument, Is.Empty);
        Assert.That(aggregate["allowDiskUse"].AsBoolean, Is.True);
    }

    [Test]
    public async Task DialogShowsSpinnerThenPlanAndKeepsQueryTabs()
    {
        var pendingPlan = new TaskCompletionSource<BsonDocument>();
        var explainStarted = new TaskCompletionSource();
        var activator = new CapturingActivator();
        string? explainedJson = null;
        Func<CancellationToken, Task<string>> load = _ => Task.FromResult("[{\"$match\":{\"status\":\"active\"}}]");
        Func<string, CancellationToken, Task<BsonDocument>> explain = (json, _) =>
        {
            explainedJson = json;
            explainStarted.SetResult();
            return pendingPlan.Task;
        };
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime, TestJavaScript>()
            .AddSingleton<IComponentActivator>(activator).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

        var root = await renderer.Dispatcher.InvokeAsync(() => renderer.BeginRenderingComponent<MessageBoxQueryComponent>(
            ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Collection"] = "Forge: trades",
                ["LoadQuery"] = load,
                ["ExplainQuery"] = explain
            })));

        await renderer.Dispatcher.InvokeAsync(() =>
        {
            var html = root.ToHtmlString();
            Assert.That(html, Does.Contain("Generating query plan..."));
            Assert.That(html, Does.Contain("progress-spinner-md"));
            Assert.That(html, Does.Contain(">Script</a>").And.Contain(">Json</a>").And.Contain(">Plan</a>"));
            Assert.That(html, Does.Match("class=\"nav-link active show\"[^>]*>\\s*Plan"));
        });
        await explainStarted.Task;
        await renderer.Dispatcher.InvokeAsync(() =>
        {
            var html = root.ToHtmlString();
            Assert.That(html, Does.Contain("Generating query plan..."));
            Assert.That(html, Does.Contain("FROM &quot;trades&quot; PIPELINE"));
        });
        pendingPlan.SetResult(BsonDocument.Parse("""
            { queryPlanner: { namespace: "db.trades", winningPlan: { stage: "COLLSCAN" } } }
            """));
        await root.QuiescenceTask;
        await renderer.Dispatcher.InvokeAsync(() =>
        {
            var html = root.ToHtmlString();
            Assert.That(html, Does.Not.Contain("Generating query plan..."));
            Assert.That(html, Does.Contain("Query execution plan").And.Contain("db.trades"));
            Assert.That(html, Does.Contain("FROM &quot;trades&quot; PIPELINE"));
        });
        Assert.That(explainedJson, Is.EqualTo("[{\"$match\":{\"status\":\"active\"}}]"));
    }

    [Test]
    public async Task DialogKeepsUserTabSelectionWhenPlanFinishes()
    {
        var pendingPlan = new TaskCompletionSource<BsonDocument>();
        var activator = new CapturingActivator();
        Func<CancellationToken, Task<string>> load = _ => Task.FromResult("[]");
        Func<string, CancellationToken, Task<BsonDocument>> explain = (_, _) => pendingPlan.Task;
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime, TestJavaScript>()
            .AddSingleton<IComponentActivator>(activator).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var root = await renderer.Dispatcher.InvokeAsync(() => renderer.BeginRenderingComponent<MessageBoxQueryComponent>(
            ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Collection"] = "trades",
                ["LoadQuery"] = load,
                ["ExplainQuery"] = explain
            })));
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var tabs = activator.Components.OfType<TabControl>().Single();
            var script = activator.Components.OfType<TabPage>().Single(x => x.Text == "Script");
            await (Task)typeof(TabControl).GetMethod("ActivatePage", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(tabs, [script])!;
        });
        pendingPlan.SetResult(new BsonDocument("ok", 1));
        await root.QuiescenceTask;
        await renderer.Dispatcher.InvokeAsync(() =>
            Assert.That(root.ToHtmlString(), Does.Match("class=\"nav-link active show\"[^>]*>\\s*Script")));
    }

    [Test]
    public async Task DialogConvertsScriptBeforeExplaining()
    {
        string? explainedJson = null;
        Func<CancellationToken, Task<string>> load = _ => Task.FromResult("FROM \"trades\" PIPELINE { WHERE status == \"active\" }");
        Func<string, CancellationToken, Task<BsonDocument>> explain = (json, _) =>
        {
            explainedJson = json;
            return Task.FromResult(new BsonDocument("ok", 1));
        };
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime, TestJavaScript>().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<MessageBoxQueryComponent>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Collection"] = "trades",
                ["LoadQuery"] = load,
                ["ExplainQuery"] = explain
            }));
            Assert.That(root.ToHtmlString(), Does.Not.Contain("text-danger"));
        });
        Assert.That(BsonSerializer.Deserialize<BsonArray>(explainedJson!), Has.Count.EqualTo(1));
    }

    [Test]
    public async Task DialogShowsExplainErrorsInPlan()
    {
        Func<CancellationToken, Task<string>> load = _ => Task.FromResult("[]");
        Func<string, CancellationToken, Task<BsonDocument>> explain = (_, _) =>
            Task.FromException<BsonDocument>(new InvalidOperationException("explain failed"));
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime, TestJavaScript>().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<MessageBoxQueryComponent>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Collection"] = "trades",
                ["LoadQuery"] = load,
                ["ExplainQuery"] = explain
            }));
            var html = root.ToHtmlString();
            Assert.That(html, Does.Contain("explain failed"));
            Assert.That(html, Does.Not.Contain("Generating query plan..."));
            Assert.That(html, Does.Match("class=\"nav-link active show\"[^>]*>\\s*Plan"));
        });
    }

    [Test]
    public async Task ClosingDialogCancelsPendingExplain()
    {
        var explainStarted = new TaskCompletionSource<CancellationToken>();
        Func<CancellationToken, Task<string>> load = _ => Task.FromResult("[]");
        Func<string, CancellationToken, Task<BsonDocument>> explain = async (_, token) =>
        {
            explainStarted.SetResult(token);
            await Task.Delay(Timeout.Infinite, token);
            return new BsonDocument();
        };
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime, TestJavaScript>().BuildServiceProvider();
        var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var root = await renderer.Dispatcher.InvokeAsync(() => renderer.BeginRenderingComponent<MessageBoxQueryComponent>(
            ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Collection"] = "trades",
                ["LoadQuery"] = load,
                ["ExplainQuery"] = explain
            })));
        var token = await explainStarted.Task;
        await renderer.DisposeAsync();
        await root.QuiescenceTask;
        Assert.That(token.IsCancellationRequested, Is.True);
    }

    private sealed class TestJavaScript : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => new(default(TValue)!);
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => new(default(TValue)!);
    }

    private sealed class CapturingActivator : IComponentActivator
    {
        public List<IComponent> Components { get; } = [];
        public IComponent CreateInstance(Type componentType)
        {
            var component = (IComponent)Activator.CreateInstance(componentType)!;
            Components.Add(component);
            return component;
        }
    }
}
