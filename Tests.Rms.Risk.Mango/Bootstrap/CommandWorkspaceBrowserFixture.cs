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
using System.Security.Claims;
using Blazored.Modal;
using Blazored.Modal.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using MongoDB.Bson;
using Moq;
using pax.BlazorChartJs;
using Rms.Risk.Mango.Interfaces;
using Rms.Risk.Mango.Pages.Admin;
using Rms.Risk.Mango.Pivot.Core;
using Rms.Risk.Mango.Pivot.Core.MongoDb;
using Rms.Risk.Mango.Services;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
internal class CommandWorkspaceBrowserFixture
{
    [Test, Explicit("Synthetic interactive fixture. Stop this test process after browser verification.")]
    public async Task Serve()
    {
        var assets = Path.Combine(Path.GetDirectoryName(typeof(AdminCommands).Assembly.Location)!, "Rms.Risk.Mango.staticwebassets");
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseSetting(WebHostDefaults.StaticWebAssetsKey, assets + ".runtime.json");
        builder.WebHost.UseStaticWebAssets();
        builder.WebHost.UseUrls("http://127.0.0.1:5103");
        builder.Services.AddRazorComponents().AddInteractiveServerComponents();
        builder.Services.AddBlazoredModal();
        ConfigureServices(builder.Services);
        await using var app = builder.Build();
        app.UseDeveloperExceptionPage();
        app.MapStaticAssets(assets + ".endpoints.json");
        var root = FindRoot();
        foreach (var (folder, route) in new[] { ("Rms.Service.Bootstrap", "/theme"), ("Rms.Risk.Mango", ""),
                     ("Rms.Risk.Mango.Pivot.UI", "/_content/Rms.Risk.Mango.Pivot.UI") })
            app.UseStaticFiles(new StaticFileOptions
            {
                FileProvider = new PhysicalFileProvider(Path.Combine(root, folder, "wwwroot")), RequestPath = route
            });
        app.UseAntiforgery();
        app.MapRazorComponents<CommandWorkspaceBrowserRoot>().AddInteractiveServerRenderMode();
        await app.RunAsync();
    }

    internal static void ConfigureServices(IServiceCollection services)
    {
        services.AddChartJs(options => options.ChartJsLocation = "/_content/Rms.Risk.Mango.Pivot.UI/js/chart.umd.min.js");
        var admin = new Mock<IMongoDbDatabaseAdminService>();
        admin.SetupGet(x => x.Database).Returns("trading");
        admin.Setup(x => x.ListCollections(It.IsAny<CancellationToken>())).ReturnsAsync(new[] { "trades", "events" });
        admin.Setup(x => x.RunCommand(It.IsAny<BsonDocument>(), It.IsAny<CancellationToken>()))
            .Returns((BsonDocument doc, CancellationToken _) => Task.FromResult(Reply(doc)));
        admin.Setup(x => x.RunCommand(It.IsAny<BsonDocument>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .Returns((BsonDocument doc, string? _, CancellationToken _) => Task.FromResult(Reply(doc)));
        var session = new Mock<IUserSession> { DefaultValue = DefaultValue.Mock };
        session.SetupProperty(x => x.Database, "Trading");
        session.SetupProperty(x => x.DatabaseInstance, "trading");
        session.SetupProperty(x => x.Collection, "trades");
        session.SetupGet(x => x.DatabaseConfig).Returns(new MongoDbConfigRecord());
        session.SetupGet(x => x.MongoDbAdmin).Returns(admin.Object);
        session.SetupGet(x => x.MongoDbAdminForAdminDatabase).Returns(admin.Object);
        services.AddSingleton(session.Object);
        services.AddSingleton<ICommandListService, CommandListService>();
        services.AddAuthorizationCore(options =>
        {
            foreach (var name in new[] { "ReadAccess", "WriteAccess", "AdminAccess" })
                options.AddPolicy(name, policy => policy.RequireAuthenticatedUser());
        });
        services.AddCascadingAuthenticationState();
        services.AddSingleton<AuthenticationStateProvider, FixtureAuthentication>();
    }

    private static BsonDocument Reply(BsonDocument command)
    {
        if (command.GetValue("key", "").ToString() == "_fixtureFailure")
            throw new MongoDB.Driver.MongoCommandException(
                new MongoDB.Driver.Core.Connections.ConnectionId(new MongoDB.Driver.Core.Servers.ServerId(
                    new MongoDB.Driver.Core.Clusters.ClusterId(), new System.Net.DnsEndPoint("fixture", 27017))),
                "Synthetic command failure", command,
                BsonDocument.Parse("""{ok:0,code:2,codeName:"BadValue",errmsg:"Synthetic invalid field path"}"""));
        return command.GetElement(0).Name switch
        {
            "listCommands" => new BsonDocument("commands", new BsonDocument(
                CommandCatalog.Guided.Select(x => x.Command).Concat(CommandCatalog.ComponentCommands.Values)
                    .Concat(CommandCatalog.ExistingPages.Keys).Distinct().Select(name => new BsonElement(name,
                        new BsonDocument { ["help"] = "Synthetic browser fixture for " + name, ["adminOnly"] = false })))),
            "buildInfo" => new BsonDocument("version", "4.4.29"),
            "hello" or "isMaster" => new BsonDocument("ismaster", true),
            "validate" => new BsonDocument { ["ok"] = 1, ["valid"] = true, ["warnings"] = new BsonArray(), ["errors"] = new BsonArray() },
            "collStats" => BsonDocument.Parse("""
                {ok:1,ns:"trading.trades",count:12500,size:8388608,storageSize:12582912,totalIndexSize:2097152,
                 nindexes:3,avgObjSize:671,sharded:false,operationTime:Timestamp(1,1),wiredTiger:{internalDetail:"JSON only"}}
                """),
            "dbStats" => BsonDocument.Parse("""
                {ok:1,db:"trading",objects:240000,collections:8,indexes:24,dataSize:536870912,
                 storageSize:335544320,indexSize:83886080,freeStorageSize:67108864,indexFreeStorageSize:16777216,
                 fsUsedSize:10737418240,fsTotalSize:21474836480,
                 raw:{"shard-a/host-a:27017":{ok:1,objects:180000,dataSize:402653184,storageSize:251658240,indexSize:62914560,
                           freeStorageSize:50331648,indexFreeStorageSize:12582912},
                      "shard-b/host-b:27017":{ok:1,objects:60000,dataSize:134217728,storageSize:83886080,indexSize:20971520,
                           freeStorageSize:16777216,indexFreeStorageSize:4194304}}}
                """),
            "listIndexes" => BsonDocument.Parse("""
                {ok:1,cursor:{id:0,firstBatch:[{name:"_id_",key:{_id:1}},
                 {name:"desk_tradeDate",key:{Desk:1,TradeDate:-1},unique:true},{name:"retention",key:{ExpiresAt:1},expireAfterSeconds:0}]}}
                """),
            "distinct" => BsonDocument.Parse("""{ok:1,values:["Credit","Equities","Rates"],operationTime:Timestamp(1,1)}"""),
            _ => new BsonDocument { ["ok"] = 1, ["fixture"] = true }
        };
    }

    private static string FindRoot()
    {
        var folder = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (folder != null && !Directory.Exists(Path.Combine(folder.FullName, "Rms.Risk.Mango"))) folder = folder.Parent;
        return folder?.FullName ?? throw new DirectoryNotFoundException("Cannot locate fixture assets.");
    }

    private sealed class FixtureAuthentication : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(
            new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "fixture")], "fixture"))));
    }
}

/// <summary>Document shell for the synthetic command workspace.</summary>
[Route("/admin/commands")]
[Route("/admin/commands/{DatabaseStr}/{DatabaseInstanceStr}/{CollectionStr}")]
[Route("/admin/list-commands")]
[Route("/admin/list-commands/{DatabaseStr}/{DatabaseInstanceStr}")]
public sealed class CommandWorkspaceBrowserRoot : ComponentBase
{
    /// <summary>Fixture database route value.</summary>
    [Parameter] public string? DatabaseStr { get; set; }
    /// <summary>Fixture instance route value.</summary>
    [Parameter] public string? DatabaseInstanceStr { get; set; }
    /// <summary>Fixture collection route value.</summary>
    [Parameter] public string? CollectionStr { get; set; }
    /// <summary>Current fixture location.</summary>
    [Inject] public NavigationManager Navigation { get; set; } = null!;
    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder b)
    {
        b.OpenElement(0, "html");
        b.OpenElement(1, "head");
        b.AddMarkupContent(2, "<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\"><base href=\"/\"><link rel=\"stylesheet\" href=\"/bootstrap/dist/css/bootstrap.min.css\"><link rel=\"stylesheet\" href=\"/theme/css/night.css\"><link rel=\"stylesheet\" href=\"/theme/css/webadk-icon-font.css\"><link rel=\"stylesheet\" href=\"/Rms.Risk.Mango.styles.css\">");
        foreach (var asset in new[] { "lib/codemirror.css", "theme/lucario.css", "addon/scroll/simplescrollbars.css" })
            b.AddMarkupContent(2, $"<link rel=\"stylesheet\" href=\"/_content/Rms.Risk.Mango.Pivot.UI/codemirror/5.59.1/{asset}\">");
        foreach (var asset in new[] { "lib/codemirror.js", "mode/simple/simple.js", "mode/javascript/javascript.js",
                     "addon/scroll/simplescrollbars.js", "addon/display/autorefresh.js" })
            b.AddMarkupContent(2, $"<script src=\"/_content/Rms.Risk.Mango.Pivot.UI/codemirror/5.59.1/{asset}\"></script>");
        b.AddMarkupContent(2, "<script src=\"/scripts/utils.js\"></script>");
        b.CloseElement();
        b.OpenElement(3, "body");
        b.AddMarkupContent(4, "<p style=\"padding:8px 16px\">Synthetic command workspace fixture - no database connection</p>");
        b.OpenComponent<CommandWorkspaceBrowserDemo>(5);
        b.AddComponentRenderMode(new InteractiveServerRenderMode(prerender: false));
        b.CloseComponent();
        b.AddMarkupContent(7, "<script src=\"/_framework/blazor.web.js\"></script>");
        b.CloseElement();
        b.CloseElement();
    }
}

/// <summary>Interactive modal boundary for the command fixture.</summary>
public sealed class CommandWorkspaceBrowserDemo : ComponentBase, IDisposable
{
    /// <summary>Current fixture location.</summary>
    [Inject] public NavigationManager Navigation { get; set; } = null!;
    /// <inheritdoc />
    protected override void OnInitialized() => Navigation.LocationChanged += LocationChanged;
    private void LocationChanged(object? sender, LocationChangedEventArgs args) => _ = InvokeAsync(StateHasChanged);
    /// <inheritdoc />
    public void Dispose() => Navigation.LocationChanged -= LocationChanged;
    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder b)
    {
        b.OpenComponent<CascadingBlazoredModal>(5);
        b.AddAttribute(6, "ChildContent", (RenderFragment)(child =>
        {
            child.OpenComponent(0, new Uri(Navigation.Uri).AbsolutePath.Contains("list-commands", StringComparison.Ordinal)
                ? typeof(ListCommands) : typeof(AdminCommands));
            child.CloseComponent();
        }));
        b.CloseComponent();
    }
}
