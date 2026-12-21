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
using Blazored.Modal;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using MongoDB.Bson;
using Moq;
using Rms.Risk.Mango.Interfaces;
using Rms.Risk.Mango.Pages.User;
using Rms.Risk.Mango.Pivot.Core.MongoDb;
using Rms.Risk.Mango.Pivot.UI.SchemaEditor;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
internal class SchemaStudioBrowserFixture
{
    [Test, Explicit("Manual browser server, not an automated test; shuts down after two minutes.")]
    public async Task Serve()
    {
        var root = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (root != null && !Directory.Exists(Path.Combine(root.FullName, "Rms.Risk.Mango"))) root = root.Parent;
        if (root == null) throw new DirectoryNotFoundException("Cannot find fixture static assets.");
        var assets = Path.Combine(TestContext.CurrentContext.TestDirectory, "Rms.Risk.Mango.staticwebassets");
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseSetting(WebHostDefaults.StaticWebAssetsKey, assets + ".runtime.json");
        builder.WebHost.UseStaticWebAssets();
        builder.WebHost.UseUrls("http://127.0.0.1:5101");
        builder.Services.AddRazorComponents().AddInteractiveServerComponents(options => options.DetailedErrors = true);
        PivotUI.AggregationPageTests.ConfigureServices(builder.Services);
        builder.Services.AddAuthorizationCore(options =>
        {
            options.AddPolicy("WriteAccess", policy => policy.RequireAuthenticatedUser());
            options.AddPolicy("AdminAccess", policy => policy.RequireAuthenticatedUser());
        });
        var session = new Mock<IUserSession> { DefaultValue = DefaultValue.Mock };
        session.SetupProperty(x => x.Database, "synthetic");
        session.SetupProperty(x => x.DatabaseInstance, "fixture");
        session.SetupProperty(x => x.Collection, "Trades");
        session.Setup(x => x.DatabaseConfig).Returns(new MongoDbConfigRecord());
        session.Setup(x => x.CanAccess(It.IsAny<Microsoft.AspNetCore.Authorization.IAuthorizationService>(), It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync(true);
        session.Setup(x => x.GetCustomAdmin(It.IsAny<string>(), It.IsAny<string>()).ListCollections(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { "Trades", "Other" });
        session.Setup(x => x.GetCustomMongoDbService(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>())
            .ScanAsync(It.IsAny<string>(), It.IsAny<CollectionScanOptions>(), It.IsAny<CancellationToken>()))
            .Returns((string pipeline, CollectionScanOptions _, CancellationToken token) => Read(pipeline, token));
        builder.Services.AddSingleton(session.Object);
        builder.Services.AddSingleton(Mock.Of<IFileDownloadService>());
        builder.Services.AddBlazoredModal();
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        await using var app = builder.Build();
        app.MapStaticAssets(assets + ".endpoints.json");
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(Path.Combine(root.FullName, "Rms.Service.Bootstrap", "wwwroot")), RequestPath = "/theme"
        });
        app.UseAntiforgery();
        app.MapRazorComponents<SchemaStudioBrowserRoot>().AddInteractiveServerRenderMode();
        using var lifetime = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        await app.RunAsync(lifetime.Token);
    }

    private static async IAsyncEnumerable<BsonDocument> Read(string pipeline, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken token)
    {
        if (pipeline.Contains("$facet", StringComparison.Ordinal))
        {
            yield return BsonDocument.Parse("""{"tested":[{"count":3}],"invalid":[{"count":1}],"identities":[{"_id":3}]}""");
            yield break;
        }
        if (pipeline.Contains("\"_wide\"", StringComparison.Ordinal))
        {
            yield return new BsonDocument(Enumerable.Range(0, 10_000).Select(i =>
                new BsonElement("field" + i.ToString("D5"), new BsonDocument("value", i))));
            yield break;
        }
        foreach (var source in new[]
        {
            """{"_id":1,"SystemId":1001,"TradeType":"Option","Department":"A","TD":{"CP":"P","Strike":"100"},"OpeningRho":{"LIBOR":0.1,"SPREAD":0.2},"RhoDetails":{"OpeningRho":{"XAU_LIBOR":{"Ccy":"XAU","CurveType":"LIBOR","Data":{"ON":1.0,"TN":2.0}},"EUR_LIBOR":{"Ccy":"EUR","CurveType":"LIBOR","CurveName":"euro","Data":{"ON":3.0}}}},"amount":{"$numberDecimal":"12.01"},"legs":[{"currency":"EUR"}]}""",
            """{"_id":2,"SystemId":1002,"TradeType":"Forward","Department":"B","TD":{"CP":"C"},"OpeningRho":{"OTHER":0.3},"RhoDetails":{"OpeningRho":{"GBP_SONIA":{"Ccy":"GBP","CurveType":"SONIA","Data":{"TN":4.0}}}},"amount":{"$numberLong":"9007199254740993"},"legs":[]}""",
            """{"_id":3,"SystemId":1003,"TradeType":"Option","Department":"A","amount":null,"settlement":{"$date":{"$numberLong":"0"}}}"""
        })
        {
            await Task.Delay(pipeline.Contains("\"_slow\"", StringComparison.Ordinal) ? 5000 : 1000, token);
            yield return BsonDocument.Parse(source);
        }
    }
}

/// <summary>Local-only synthetic fixture shell; it never creates database connections.</summary>
[Route("/schema-editor-fixture")]
[Route("/schema-studio-fixture")]
public sealed class SchemaStudioBrowserRoot : ComponentBase
{
    /// <summary>Chooses the isolated editor or complete page fixture.</summary>
    [Inject] public NavigationManager Navigation { get; set; } = null!;
    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "html");
        builder.OpenElement(1, "head");
        builder.AddMarkupContent(2, """<base href="/"><meta name="viewport" content="width=device-width, initial-scale=1"><link rel="stylesheet" href="/theme/css/night.css"><link rel="stylesheet" href="/Rms.Risk.Mango.styles.css"><script src="/scripts/utils.js"></script>""");
        foreach (var asset in new[] { "lib/codemirror.css", "theme/lucario.css", "addon/scroll/simplescrollbars.css", "addon/hint/show-hint.css", "addon/fold/foldgutter.css", "addon/display/fullscreen.css", "addon/dialog/dialog.css" })
            builder.AddMarkupContent(2, $"<link rel=\"stylesheet\" href=\"/_content/Rms.Risk.Mango.Pivot.UI/codemirror/5.59.1/{asset}\">");
        foreach (var asset in new[] { "lib/codemirror.js", "mode/simple/simple.js", "mode/javascript/javascript.js", "addon/scroll/simplescrollbars.js",
            "addon/display/autorefresh.js", "addon/display/fullscreen.js", "addon/hint/show-hint.js", "addon/fold/foldcode.js", "addon/fold/foldgutter.js",
            "addon/fold/brace-fold.js", "addon/search/searchcursor.js", "addon/search/search.js", "addon/search/jump-to-line.js", "addon/dialog/dialog.js" })
            builder.AddMarkupContent(2, $"<script src=\"/_content/Rms.Risk.Mango.Pivot.UI/codemirror/5.59.1/{asset}\"></script>");
        builder.CloseElement();
        builder.OpenElement(3, "body");
        builder.AddMarkupContent(4, "<h2>Synthetic Schema Studio fixture - no database access</h2>");
        builder.OpenComponent<SchemaStudioBrowserDemo>(5);
        builder.AddAttribute(6, nameof(SchemaStudioBrowserDemo.ShowPage), new Uri(Navigation.Uri).AbsolutePath == "/schema-studio-fixture");
        builder.AddComponentRenderMode(new InteractiveServerRenderMode(prerender: false));
        builder.CloseComponent();
        builder.AddMarkupContent(7, """<script src="/_framework/blazor.web.js"></script>""");
        builder.CloseElement();
        builder.CloseElement();
    }
}

/// <summary>Hosts real components with synthetic input for explicit local browser verification.</summary>
public sealed class SchemaStudioBrowserDemo : ComponentBase
{
    /// <summary>Whether to display the real collection page.</summary>
    [Parameter] public bool ShowPage { get; set; }
    private readonly SchemaEditorSession _session = new();
    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _session.Replace(BsonDocument.Parse("""
            {"bsonType":"object","properties":{"amount":{"bsonType":["decimal","long"],"minimum":{"$numberDecimal":"0.01"}},
            "legs":{"bsonType":"array","items":{"bsonType":"object","properties":{"currency":{"bsonType":"string"}}}}},"required":["amount"]}
            """));
    }
    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenComponent<CascadingBlazoredModal>(0);
        builder.AddAttribute(1, "ChildContent", (RenderFragment)(child =>
        {
            if (ShowPage)
            {
                child.OpenComponent<SchemaStudio>(0);
                child.CloseComponent();
            }
            else
            {
                child.OpenComponent<SchemaJsonEditor>(1);
                child.AddAttribute(2, nameof(SchemaJsonEditor.Session), _session);
                child.CloseComponent();
            }
        }));
        builder.CloseComponent();
    }
}
