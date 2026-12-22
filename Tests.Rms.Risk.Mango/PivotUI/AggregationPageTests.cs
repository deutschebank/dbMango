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
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using MongoDB.Bson;
using Moq;
using pax.BlazorChartJs;
using Rms.Risk.Mango;
using Rms.Risk.Mango.Interfaces;
using Rms.Risk.Mango.Pages.User;
using Rms.Risk.Mango.Pivot.Core.Models;
using Rms.Risk.Mango.Pivot.UI.AggregationEditor;
using Rms.Risk.Mango.Pivot.UI.Forms;
using Rms.Risk.Mango.Pivot.UI.Services;

namespace Tests.Rms.Risk.Mango.PivotUI;

[TestFixture]
internal class AggregationPageTests
{
    internal static void ConfigureServices(IServiceCollection services)
    {
        var session = new Mock<IUserSession> { DefaultValue = DefaultValue.Mock };
        session.SetupProperty(s => s.Database, "db");
        session.SetupProperty(s => s.DatabaseInstance, "instance");
        session.SetupProperty(s => s.Collection, "trades");
        session.Setup(s => s.MongoDbAdmin.ListCollections(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { "trades", "other" });
        session.Setup(s => s.CanAccess(It.IsAny<IAuthorizationService>(), It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync(true);
        services.AddSingleton(session.Object).AddSingleton(Mock.Of<IPivotSharingService>());
        services.AddOptions<DbMangoSettings>();
        services.AddChartJs(options => options.ChartJsLocation = "/_content/Rms.Risk.Mango.Pivot.UI/js/chart.umd.min.js");
        services.AddAuthorizationCore(options => options.AddPolicy("ReadAccess", policy => policy.RequireAuthenticatedUser()));
        services.AddCascadingAuthenticationState();
        services.AddSingleton<AuthenticationStateProvider, FixtureAuthentication>();
    }

    [TestCase(AggregationSyntax.Afh, AggregationSyntax.Afh)]
    [TestCase(AggregationSyntax.Afh, AggregationSyntax.Json)]
    [TestCase(AggregationSyntax.Json, AggregationSyntax.Afh)]
    [TestCase(AggregationSyntax.Json, AggregationSyntax.Json)]
    public async Task ClipboardAcceptsEitherSyntaxAndCopyAndFormatFollowSelection(AggregationSyntax input, AggregationSyntax mode)
    {
        var js = new ClipboardJavaScript
        {
            Clipboard = input == AggregationSyntax.Afh ? """/* source */ FROM "trades" PIPELINE { PROJECT amount, [KEYS] LIMIT 5 }"""
                : """/* source */ [{"$project":{"amount":1,[KEYS]}},{"$limit":5}]"""
        };
        var activator = new CapturingActivator();
        var services = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime>(js)
            .AddSingleton<IComponentActivator>(activator).AddSingleton<NavigationManager>(new FixtureNavigation());
        ConfigureServices(services);
        await using var provider = services.BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<Aggregate>();
            var page = activator.Components.OfType<Aggregate>().Single();
            typeof(Aggregate).GetProperty("IsReady", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(page, true);
            await page.SetParametersAsync(ParameterView.Empty);
            var editor = activator.Components.OfType<AggregationEditor>().Single();
            await Invoke(editor, "SetSyntax", mode);
            await Invoke(page, "Paste");
            Assert.That(GetState(page).Stages.All(stage => stage.Syntax == mode), Is.True);
            Assert.That(GetState(page).Stages, Has.Count.EqualTo(2));
            await Invoke(page, "Copy");
            Assert.That(js.Copied.TrimStart(), mode == AggregationSyntax.Afh ? Does.StartWith("FROM") : Does.StartWith("["));
            Assert.That(js.Copied, Does.Contain("[KEYS]"));
            Assert.That(AggregationDocument.ReadEither(js.Copied, "trades").Stages, Has.Count.EqualTo(2));
            Assert.That(js.Storage["Aggregate"].TrimStart(), Does.StartWith("["));
            var html = root.ToHtmlString();
            Assert.That(html, Does.Not.Contain(">Visual Editor<").And.Not.Contain(">Text Editor<").And.Contain("aggregate-editor"));
            Assert.That(html, Does.Contain("Script help").And.Contain("Aggregation pipeline").And.Contain(">Stages</a>").And.Contain(">Keys</a>"));

            var code = activator.Components.OfType<FormCodeEditor>().Last();
            await code.UpdateScriptField(mode == AggregationSyntax.Afh ? "LIMIT    7" : """{"$limit":7}""");
            await Invoke(page, "Copy");
            Assert.That(AggregationDocument.Json(AggregationDocument.ReadEither(js.Copied, "trades").Stages[0], "trades")["$limit"].AsInt32, Is.EqualTo(7),
                "Copy must flush typing before the auto-apply delay.");
            await code.UpdateScriptField(mode == AggregationSyntax.Afh ? "LIMIT    8" : """{ "$limit" : 8 }""");
            await Invoke(page, "Format");
            Assert.That(AggregationDocument.Json(GetState(page).Stages[0], "trades")["$limit"].AsInt32, Is.EqualTo(8));
            Assert.That(GetState(page).Stages[0].Syntax, Is.EqualTo(mode));
            Assert.That(activator.Components.OfType<FormCodeEditor>().Last().Text, Does.Not.Contain("LIMIT    "));

            string? command = null;
            Mock.Get(provider.GetRequiredService<IUserSession>().MongoDb)
                .Setup(service => service.ExplainAsync(It.IsAny<string>(), It.IsAny<CancellationToken>(), true))
                .Callback<string, CancellationToken, bool>((text, _, _) => command = text)
                .ReturnsAsync(new BsonDocument("queryPlanner", new BsonDocument("plan", "fixture")));
            await Invoke(page, "Explain");
            Assert.That(command, Is.Not.Null);
            Assert.That(BsonDocument.Parse(command!)["pipeline"][0]["$limit"].AsInt32, Is.EqualTo(8),
                "Execution must receive a JSON pipeline regardless of presentation mode.");

            js.Clipboard = input == AggregationSyntax.Afh
                ? """FROM "trades" PIPELINE { WHERE [ARBITRARY_FILTER] PROJECT amount, [KEYS] LIMIT 5 }"""
                : """[{"$match":{"$and":[[ARBITRARY_FILTER]]}},{"$project":{"amount":1,[KEYS]}},{"$limit":5}]""";
            await Invoke(page, "Paste");
            Assert.That(GetState(page).Stages, Has.Count.EqualTo(3));
            await Invoke(page, "Format");
            await Invoke(page, "Copy");
            Assert.That(js.Copied, Does.Contain("[ARBITRARY_FILTER]").And.Contain("[KEYS]"));
            Assert.That(js.Copied, Does.Not.Contain("__mango_parameter_"));
            Assert.That(AggregationDocument.ReadEither(js.Copied, "trades").Stages, Has.Count.EqualTo(3));
            var before = GetState(page);
            js.Clipboard = "[broken pipeline";
            await Invoke(page, "Paste");
            Assert.That(GetState(page), Is.SameAs(before), "Invalid pasted source must not replace the valid document.");
            Assert.That((string)typeof(Aggregate).GetProperty("Result", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(page)!, Does.Not.EqualTo("{}"));
            var copied = js.Copied;
            await activator.Components.OfType<FormCodeEditor>().Last().UpdateScriptField("[invalid stage");
            await Invoke(page, "Copy");
            Assert.That(js.Copied, Is.EqualTo(copied), "Invalid pending stage source must not be copied as a valid query.");
        });
    }

    [TestCase(AggregationSyntax.Afh)]
    [TestCase(AggregationSyntax.Json)]
    public void FormattingAndRestorePreserveDisabledStagesAndResolveStorageConflictsExplicitly(AggregationSyntax syntax)
    {
        var state = AggregationDocument.Read("""[{"$lookup":{"from":"other","as":"items","pipeline":[{"$limit":3},{"$skip":1}]}},{"$project":{"amount":1,[KEYS]}}]""", AggregationSyntax.Json, "trades");
        state.Stages[0].Pipelines["/$lookup/pipeline"][1].Enabled = false;
        state.Stages[1].Enabled = false;
        AggregationDocument.Export(state, AggregationSyntax.Json, true);
        var formatted = AggregationDocument.Format(state, syntax);
        Assert.That(AggregationDocument.All(formatted.Stages).Select(s => (s.Id, s.Enabled)),
            Is.EqualTo(AggregationDocument.All(state.Stages).Select(s => (s.Id, s.Enabled))));
        Assert.That(AggregationDocument.All(formatted.Stages).All(s => s.Syntax == syntax), Is.True);
        Assert.That(formatted.Stages[1].Text, Does.Contain("[KEYS]"));
        var page = new Aggregate();
        typeof(Aggregate).GetProperty("UserSession", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!
            .SetValue(page, Mock.Of<IUserSession>(s => s.Collection == "trades"));
        typeof(Aggregate).GetMethod("RestoreQuery", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(page, [state.ExportedText, state]);
        Assert.That(AggregationDocument.All(GetState(page).Stages).Count(s => !s.Enabled), Is.EqualTo(2));
        typeof(Aggregate).GetMethod("RestoreQuery", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(page, ["""[{"$limit":9}]""", state]);
        Assert.That(typeof(Aggregate).GetField("_visualConflict", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(page), Is.True);
        Assert.That(AggregationDocument.All(GetState(page).Stages).Count(s => !s.Enabled), Is.EqualTo(2));
    }

    [Test]
    public void OnlyUnifiedAggregationRoutesRemain()
    {
        var assembly = typeof(Aggregate).Assembly;
        var templates = assembly.GetTypes().SelectMany(type => type.GetCustomAttributes<RouteAttribute>()).Select(route => route.Template).ToArray();
        Assert.That(templates, Does.Contain("/user/aggregate"));
        Assert.That(templates.Any(route => route.StartsWith("/user/afh", StringComparison.Ordinal)), Is.False);
    }

    private static AggregationEditorState GetState(Aggregate page) =>
        (AggregationEditorState)typeof(Aggregate).GetField("_visualState", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(page)!;
    private static async Task Invoke(object component, string name, params object[] args)
    {
        var result = component.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic, args.Select(a => a.GetType()).ToArray())!.Invoke(component, args);
        if (result is Task task) await task;
    }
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
    private sealed class ClipboardJavaScript : IJSRuntime
    {
        public string Clipboard { get; set; } = "";
        public string Copied { get; private set; } = "";
        public Dictionary<string, string> Storage { get; } = [];
        public ValueTask<T> InvokeAsync<T>(string name, object?[]? args)
        {
            if (name == "DashboardUtils.CopyToClipboard") Copied = (string)args![0]!;
            if (name == "localStorage.setItem") Storage[(string)args![0]!] = (string)args[1]!;
            return new(name == "DashboardUtils.PasteFromClipboard" ? (T)(object)Clipboard : default!);
        }
        public ValueTask<T> InvokeAsync<T>(string name, CancellationToken token, object?[]? args)
        {
            if (name == "DashboardUtils.CopyToClipboard") Copied = (string)args![0]!;
            if (name == "localStorage.setItem") Storage[(string)args![0]!] = (string)args[1]!;
            return new(name == "DashboardUtils.PasteFromClipboard" ? (T)(object)Clipboard : default!);
        }
    }
    private sealed class FixtureNavigation : NavigationManager
    {
        public FixtureNavigation() => Initialize("http://localhost/", "http://localhost/user/aggregate");
        protected override void NavigateToCore(string uri, bool forceLoad) { }
    }
    private sealed class FixtureAuthentication : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() =>
            Task.FromResult(new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "fixture")], "fixture"))));
    }
}
