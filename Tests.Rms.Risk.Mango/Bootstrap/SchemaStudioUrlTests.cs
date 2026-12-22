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
using Blazored.Modal;
using Blazored.Modal.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using MongoDB.Bson;
using MongoDB.Driver;
using Moq;
using Rms.Risk.Mango.Interfaces;
using Rms.Risk.Mango.Pages.User;
using Rms.Risk.Mango.Shared;
using Rms.Risk.Mango.Pivot.UI.Controls;
using Rms.Risk.Mango.Pivot.UI.Forms;
using Rms.Risk.Mango.Pivot.UI.SchemaEditor;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
internal class SchemaStudioUrlTests
{
    [TestCase(false, "instance", false, false)]
    [TestCase(true, "instance #1", false, false)]
    [TestCase(true, "", false, false)]
    [TestCase(false, "instance", true, true)]
    [TestCase(false, "instance", false, true)]
    public async Task InitializationAndConfirmedCollectionChangesSynchronizeTheUrl(bool routed, string instance, bool cancel, bool unsaved)
    {
        var session = new Mock<IUserSession> { DefaultValue = DefaultValue.Mock };
        session.SetupProperty(x => x.Database, "session-db");
        session.SetupProperty(x => x.DatabaseInstance, "instance");
        session.SetupProperty(x => x.Collection, "missing");
        session.Setup(x => x.CanAccess(It.IsAny<IAuthorizationService>(), It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync(true);
        session.Setup(x => x.GetCustomAdmin(It.IsAny<string>(), It.IsAny<string>()).ListCollections(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { "Trades #1", "Other? collection", "Trades #1-Meta", "Other? collection-Meta" });
        session.Setup(x => x.GetCustomMongoDbService(It.IsAny<string>(), It.IsAny<string>(), "Trades #1-Meta")
            .FindAsync(It.IsAny<FilterDefinition<BsonDocument>>(), false, null, 1, It.IsAny<CancellationToken>()))
            .Returns(Published("first"));
        session.Setup(x => x.GetCustomMongoDbService(It.IsAny<string>(), It.IsAny<string>(), "Other? collection-Meta")
            .FindAsync(It.IsAny<FilterDefinition<BsonDocument>>(), false, null, 1, It.IsAny<CancellationToken>()))
            .Returns(Published("second"));
        var js = new Mock<IJSRuntime>();
        ConfigureViewport(js);
        var modal = new Mock<IModalService>();
        var reference = new Mock<IModalReference>();
        reference.SetupGet(x => x.Result).Returns(Task.FromResult(cancel ? ModalResult.Cancel() : ModalResult.Ok(true)));
        modal.Setup(x => x.Show<MessageBoxKeyValueComponent>(It.IsAny<string>(), It.IsAny<ModalParameters>(), It.IsAny<ModalOptions>()))
            .Returns(reference.Object);
        var activator = new Capture();
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IComponentActivator>(activator)
            .AddSingleton(session.Object).AddSingleton(js.Object).AddSingleton(Mock.Of<IAuthorizationService>())
            .AddSingleton(Mock.Of<IFileDownloadService>()).AddSingleton<NavigationManager>(new TestNavigation()).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync<TestPage>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["DatabaseStr"] = routed ? "risk db" : null,
                ["DatabaseInstanceStr"] = routed ? instance : null,
                ["CollectionStr"] = routed ? "Trades #1" : null
            }));
            var page = activator.Page!;
            page.Modal = modal.Object;
            await Invoke(page, "OnAfterRenderAsync", true);
            var prefix = "http://localhost/app/user/schema/" + (routed ? "risk%20db" : "session-db");
            if (!string.IsNullOrWhiteSpace(instance)) prefix += "/" + Uri.EscapeDataString(instance);
            Assert.That(Urls(), Is.EqualTo(new[] { prefix + "/Trades%20%231" }));
            Assert.That(session.Object.Collection, Is.EqualTo("Trades #1"));
            var draftField = typeof(SchemaStudio).GetField("_session", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var currentDraft = (SchemaEditorSession)draftField.GetValue(page)!;
            Assert.That(currentDraft.Snapshot["title"].AsString, Is.EqualTo("first"));
            Assert.That(modal.Invocations, Is.Empty);
            var cleanText = currentDraft.Text;
            currentDraft.Text = "{";
            typeof(SchemaStudio).GetMethod("Edited", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(page, null);
            Assert.That(IsDirty(), Is.True);
            currentDraft.Text = cleanText.ReplaceLineEndings("\n");
            typeof(SchemaStudio).GetMethod("Edited", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(page, null);
            Assert.That(IsDirty(), Is.False);
            currentDraft.Replace(new BsonDocument("bsonType", "object"));
            Assert.That(IsDirty(), Is.True);
            currentDraft.Undo();
            Assert.That(IsDirty(), Is.False);
            await Invoke(page, "ChangeCollection", "Trades #1");
            Assert.That(draftField.GetValue(page), Is.SameAs(currentDraft));
            Assert.That(Urls(), Has.Length.EqualTo(1));

            if (unsaved)
            {
                currentDraft.Text = "{";
            }
            await Invoke(page, "ChangeCollection", "Other? collection");
            Assert.That(Urls(), Is.EqualTo(cancel
                ? new[] { prefix + "/Trades%20%231" }
                : new[] { prefix + "/Trades%20%231", prefix + "/Other%3F%20collection" }));
            Assert.That(session.Object.Collection, Is.EqualTo(cancel ? "Trades #1" : "Other? collection"));
            Assert.That(modal.Invocations, Has.Count.EqualTo(unsaved ? 1 : 0));
            var selectedDraft = (SchemaEditorSession)draftField.GetValue(page)!;
            Assert.That(selectedDraft.Snapshot["title"].AsString, Is.EqualTo(cancel ? "first" : "second"));
            Assert.That(selectedDraft.HasPendingText, Is.EqualTo(cancel));
            Assert.That(typeof(SchemaStudio).GetField("_revision", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(page), Is.EqualTo(cancel ? "first" : "second"));
            Assert.That(typeof(SchemaStudio).GetField("_error", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(page), Is.Null);
            bool IsDirty() => (bool)typeof(SchemaStudio).GetProperty("HasUnsavedChanges", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(page)!;
        });

        string?[] Urls() => js.Invocations.Where(x => Equals(x.Arguments[0], "DashboardUtils.ChangeUrl"))
            .Select(x => (string?)((object?[])x.Arguments[1]!)[0]).ToArray();
    }

    private static async IAsyncEnumerable<BsonDocument> Published(string title)
    {
        await Task.Yield();
        yield return new BsonDocument
        {
            ["Schema"] = new BsonDocument { ["bsonType"] = "object", ["title"] = title },
            ["Revision"] = title
        };
    }

    private static void ConfigureViewport(Mock<IJSRuntime> js)
    {
        var module = new Mock<IJSObjectReference>();
#pragma warning disable BL0016
        module.Setup(x => x.InvokeAsync<IJSObjectReference>("fitViewport", It.IsAny<object?[]>())).ReturnsAsync(module.Object);
        js.Setup(x => x.InvokeAsync<IJSObjectReference>("import", It.IsAny<object?[]>())).ReturnsAsync(module.Object);
#pragma warning restore BL0016
    }

    private static async Task Invoke(SchemaStudio page, string method, params object[] args) =>
        await (Task)typeof(SchemaStudio).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(page, args)!;

    [TestCase(false)]
    [TestCase(true)]
    public async Task ValidatorDialogRequiresValidatedTextAndClosingItDoesNotWrite(bool pendingText)
    {
        var session = new Mock<IUserSession> { DefaultValue = DefaultValue.Mock };
        session.SetupProperty(x => x.Database, "risk");
        session.SetupProperty(x => x.DatabaseInstance, "instance");
        session.SetupProperty(x => x.Collection, "Trades");
        session.Setup(x => x.CanAccess(It.IsAny<IAuthorizationService>(), It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync(true);
        session.Setup(x => x.GetCustomAdmin("risk", "instance").ListCollections(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { "Trades" });
        session.Setup(x => x.GetCustomAdmin("risk", "instance").RunCommand(It.IsAny<BsonDocument>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BsonDocument.Parse("""{"cursor":{"firstBatch":[{"options":{}}]}}"""));
        var modal = new Mock<IModalService>();
        var reference = new Mock<IModalReference>();
        var closed = new TaskCompletionSource<ModalResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        reference.SetupGet(x => x.Result).Returns(closed.Task);
        modal.Setup(x => x.Show<SchemaDeploymentDialog>(It.IsAny<string>(), It.IsAny<ModalParameters>(), It.IsAny<ModalOptions>()))
            .Returns(reference.Object);
        var activator = new Capture();
        var js = new Mock<IJSRuntime>();
        ConfigureViewport(js);
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IComponentActivator>(activator)
            .AddSingleton(session.Object).AddSingleton(js.Object).AddSingleton(Mock.Of<IAuthorizationService>())
            .AddSingleton(Mock.Of<IFileDownloadService>()).AddSingleton<NavigationManager>(new TestNavigation()).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync<TestPage>();
            var page = activator.Page!;
            page.Modal = modal.Object;
            await Invoke(page, "OnAfterRenderAsync", true);
            var draft = (SchemaEditorSession)typeof(SchemaStudio).GetField("_session", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(page)!;
            draft.Replace(new BsonDocument("bsonType", "object"));
            if (pendingText) draft.Text = "{";
            var opening = Invoke(page, "OpenDeployment");
            if (pendingText)
            {
                await opening;
                Assert.That(modal.Invocations, Is.Empty);
                Assert.That(draft.Text, Is.EqualTo("{"));
            }
            else
            {
                Assert.That(opening.IsCompleted, Is.False);
                await Invoke(page, "OpenDeployment");
                Assert.That(modal.Invocations, Has.Count.EqualTo(1));
                Assert.That(modal.Invocations[0].Arguments[0], Is.EqualTo("Use! - server validator: Trades"));
                Assert.That(typeof(SchemaStudio).GetField("_deployment", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(page), Is.Not.Null);
                var dialogParameters = Parameters();
                await renderer.RenderComponentAsync<SchemaDeploymentDialog>(ParameterView.FromDictionary(dialogParameters));
                var dialog = activator.Components.OfType<SchemaDeploymentDialog>().Single();
                var level = activator.Components.OfType<FormItemSelect<string>>().Single(x => x.Name == "Validation level");
                var action = activator.Components.OfType<FormItemSelect<string>>().Single(x => x.Name == "Validation action");
                await level.ValueChanged.InvokeAsync("moderate");
                await action.ValueChanged.InvokeAsync("warn");
                await dialog.Refresh(Parameters());
                var command = dialog.Command!;
                Assert.That(command["validationLevel"].AsString, Is.EqualTo("moderate"));
                Assert.That(command["validationAction"].AsString, Is.EqualTo("warn"));

                typeof(SchemaStudio).GetField("_busy", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(page, true);
                await dialog.Refresh(Parameters());
                var buttons = activator.Components.OfType<FormButton>().ToDictionary(x => x.Name);
                Assert.That(buttons["Close"].Enabled, Is.False);
                Assert.That(buttons["Confirm audited server change..."].Enabled, Is.False);
                typeof(SchemaStudio).GetField("_busy", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(page, false);
                closed.SetResult(ModalResult.Cancel());
                await opening;
                Assert.That(typeof(SchemaStudio).GetField("_deployment", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(page), Is.Null);

                Dictionary<string, object?> Parameters() => (Dictionary<string, object?>)typeof(SchemaStudio)
                    .GetMethod("DeploymentParameters", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(page, null)!;
            }
            var commands = Mock.Get(session.Object.GetCustomAdmin("risk", "instance")).Invocations
                .Where(x => x.Method.Name == "RunCommand").Select(x => (BsonDocument)x.Arguments[0]!).ToArray();
            Assert.That(commands, Has.Length.EqualTo(pendingText ? 0 : 1));
            Assert.That(commands.All(x => x.Contains("listCollections")), Is.True);
        });
    }

    [Test]
    public async Task DiscoveryFormControlsPreserveNumericLimitsAndReportInvalidInput()
    {
        var activator = new Capture();
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IComponentActivator>(activator)
            .AddSingleton(Mock.Of<IUserSession>()).AddSingleton(Mock.Of<IJSRuntime>())
            .AddSingleton(Mock.Of<IAuthorizationService>()).AddSingleton<NavigationManager>(new TestNavigation()).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<TestPage>(ParameterView.FromDictionary(new Dictionary<string, object?>
            { ["DiscoveryOnly"] = true }));
            var page = activator.Page!;
            var discovery = activator.Components.OfType<SchemaDiscoveryDialog>().Single();
            var numbers = activator.Components.OfType<FormItemText>().ToDictionary(x => x.Name);
            Assert.That(numbers.Values.All(x => x.InputType == "number"), Is.True);
            Assert.That(root.ToHtmlString(), Does.Contain("min=\"1\" max=\"1000000\""));
            Set("_collection", "Trades");
            Set("_collections", new[] { "Trades" });

            await numbers["Document budget"].ValueChanged.InvokeAsync("3000000000");
            await numbers["Timeout (seconds)"].ValueChanged.InvokeAsync("60");
            CheckSettings();
            Assert.That(Get("_documentBudget"), Is.EqualTo(3_000_000_000L));
            Assert.That(Get("_seconds"), Is.EqualTo(60));
            await discovery.FilterChanged.InvokeAsync(new BsonDocument("desk", "FX"));
            Assert.That(discovery.Filter.Snapshot["desk"].AsString, Is.EqualTo("FX"));
            await discovery.RetainValuesChanged.InvokeAsync(true);
            Assert.That(Get("_retainValues"), Is.True);

            await numbers["Depth"].ValueChanged.InvokeAsync("1.5");
            Assert.That(Assert.Throws<TargetInvocationException>(CheckSettings)!.InnerException, Is.TypeOf<FormatException>());
            Assert.That(root.ToHtmlString(), Does.Contain("value=\"1.5\""));
            await numbers["Depth"].ValueChanged.InvokeAsync("100");
            await numbers["Distinct paths"].ValueChanged.InvokeAsync("50000");
            CheckSettings();
            Assert.That(Get("_depth"), Is.EqualTo(100));
            Assert.That(Get("_paths"), Is.EqualTo(50_000));
            Assert.That(numbers["Depth"].Max, Is.EqualTo("100"));
            Assert.That(numbers["Distinct paths"].Max, Is.EqualTo("50000"));

            await numbers["Distinct paths"].ValueChanged.InvokeAsync("50001");
            Assert.That(Assert.Throws<TargetInvocationException>(CheckSettings)!.InnerException, Is.TypeOf<ArgumentOutOfRangeException>());
            await numbers["Distinct paths"].ValueChanged.InvokeAsync("50000");
            await numbers["Depth"].ValueChanged.InvokeAsync("101");
            Assert.That(Assert.Throws<TargetInvocationException>(CheckSettings)!.InnerException, Is.TypeOf<ArgumentOutOfRangeException>());
            await numbers["Depth"].ValueChanged.InvokeAsync("4");
            CheckSettings();

            await discovery.ModeChanged.InvokeAsync("full");
            await page.SetParametersAsync(ParameterView.Empty);
            Assert.That(numbers["Sample documents"].Enabled, Is.False);
            Assert.That(numbers["Document budget"].Enabled, Is.True);
            Set("_busy", true);
            await page.SetParametersAsync(ParameterView.Empty);
            Assert.That(numbers.Values.All(x => !x.Enabled), Is.True);
            Set("_busy", false);

            await numbers["Timeout (seconds)"].ValueChanged.InvokeAsync("");
            var executed = false;
            await Invoke(page, "Operation", (Func<Task>)(() =>
            {
                executed = true;
                return Task.CompletedTask;
            }));
            Assert.That(executed, Is.False);
            Assert.That(root.ToHtmlString(), Does.Contain("Timeout (seconds) must be a whole number").And.Contain("role=\"alert\""));

            void Set(string field, object value) => typeof(SchemaStudio).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(page, value);
            object? Get(string field) => typeof(SchemaStudio).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(page);
            void CheckSettings() => typeof(SchemaStudio).GetMethod("CheckSettings", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(page, null);
        });
    }

    private sealed class Capture : IComponentActivator
    {
        public TestPage? Page { get; private set; }
        public List<IComponent> Components { get; } = [];

        public IComponent CreateInstance(Type type)
        {
            var component = (IComponent)Activator.CreateInstance(type)!;
            Components.Add(component);
            if (component is TestPage page)
                Page = page;

            return component;
        }
    }

    public sealed class TestPage : SchemaStudio
    {
        [Parameter] public bool DiscoveryOnly { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            if (DiscoveryOnly)
            {
                var parameters = (Dictionary<string, object?>)typeof(SchemaStudio)
                    .GetMethod("DiscoveryParameters", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(this, null)!;
                builder.OpenComponent<SchemaDiscoveryDialog>(0);
                foreach (var parameter in parameters)
                    builder.AddAttribute(1, parameter.Key, parameter.Value);
                builder.CloseComponent();
            }
        }
    }

    private sealed class TestNavigation : NavigationManager
    {
        public TestNavigation() => Initialize("http://localhost/app/", "http://localhost/app/user/schema");
        protected override void NavigateToCore(string uri, bool forceLoad) =>
            throw new InvalidOperationException("URL synchronization must not navigate away from the editor.");
    }
}
