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
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components;
using Blazored.Modal;
using Blazored.Modal.Services;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using MongoDB.Bson;
using Rms.Risk.Mango.Pivot.Core.Models;
using Rms.Risk.Mango.Pivot.UI.AggregationEditor;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
internal class AggregationEditorBrowserFixture
{
    private static string Assets => Path.Combine(Path.GetDirectoryName(typeof(AggregationEditorHost).Assembly.Location)!, "Rms.Risk.Mango.staticwebassets");

    [Test]
    public async Task ApplicationStylesheetIncludesEditorLayout()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseSetting(WebHostDefaults.StaticWebAssetsKey, Assets + ".runtime.json");
        builder.WebHost.UseStaticWebAssets();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var app = builder.Build();
        app.MapStaticAssets(Assets + ".endpoints.json");
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        using var client = new HttpClient { BaseAddress = new Uri(address) };
        var stylesheet = await client.GetStringAsync("/Rms.Risk.Mango.styles.css");
        var import = System.Text.RegularExpressions.Regex.Match(stylesheet,
            "@import '(_content/Rms\\.Risk\\.Mango\\.Pivot\\.UI/[^']+)'");
        Assert.That(import.Success, Is.True, "The app stylesheet must import the shared editor's scoped CSS.");
        var editorStyles = await client.GetStringAsync("/" + import.Groups[1].Value);
        Assert.That(editorStyles, Does.Contain(".ae-layout").And.Contain(".ae-reference").And.Contain(".ae-stage-code"));
        Assert.That(editorStyles, Does.Contain(".schema-json").And.Contain(".schema-json-fullscreen"));
        Assert.That(stylesheet, Does.Contain(".review-tree").And.Contain(".review-hover").And.Contain(".review-details"));
    }

    [Test, Explicit("Local interactive browser fixture; stop the owning test process after verification.")]
    public async Task Serve()
    {
        var root = FindRoot();
        var builder = WebApplication.CreateBuilder();
        var assets = Assets;
        builder.WebHost.UseSetting(WebHostDefaults.StaticWebAssetsKey, assets + ".runtime.json");
        builder.WebHost.UseStaticWebAssets();
        builder.Services.AddRazorComponents().AddInteractiveServerComponents();
        global::Tests.Rms.Risk.Mango.PivotUI.AggregationPageTests.ConfigureServices(builder.Services);
        builder.Services.AddBlazoredModal();
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        builder.WebHost.UseUrls("http://127.0.0.1:5099");
        await using var app = builder.Build();
        app.MapStaticAssets(assets + ".endpoints.json");
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(Path.Combine(root, "Rms.Risk.Mango.Pivot.UI", "wwwroot")),
            RequestPath = "/_content/Rms.Risk.Mango.Pivot.UI"
        });
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(Path.Combine(root, "Rms.Service.Bootstrap", "wwwroot")),
            RequestPath = "/theme"
        });
        app.UseAntiforgery();
        app.MapRazorComponents<AggregationBrowserRoot>().AddInteractiveServerRenderMode();
        await app.RunAsync();
    }

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Rms.Risk.Mango.Pivot.UI"))) dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("Cannot locate browser fixture sources.");
    }
}

/// <summary>Document shell for the explicit local browser fixture.</summary>
[Route("/")]
[Route("/json-pivot")]
[Route("/user/aggregate")]
[Route("/user/aggregate/{DatabaseStr}/{CollectionStr}")]
[Route("/user/aggregate/{DatabaseStr}/{DatabaseInstanceStr}/{CollectionStr}")]
public sealed class AggregationBrowserRoot : ComponentBase
{
    /// <summary>Database route parameter for the real aggregation page.</summary>
    [Parameter] public string? DatabaseStr { get; set; }
    /// <summary>Instance route parameter for the real aggregation page.</summary>
    [Parameter] public string? DatabaseInstanceStr { get; set; }
    /// <summary>Collection route parameter for the real aggregation page.</summary>
    [Parameter] public string? CollectionStr { get; set; }
    /// <summary>Identifies the requested fixture scenario.</summary>
    [Inject] public NavigationManager Navigation { get; set; } = null!;
    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder b)
    {
        b.OpenElement(0, "html");
        b.OpenElement(1, "head");
        b.AddMarkupContent(2, "<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\"><base href=\"/\"><link rel=\"stylesheet\" href=\"/theme/css/night.css\"><link rel=\"stylesheet\" href=\"/theme/css/webadk-icon-font.css\"><link rel=\"stylesheet\" href=\"/Rms.Risk.Mango.styles.css\">");
        foreach (var asset in new[] { "lib/codemirror.css", "theme/lucario.css", "addon/scroll/simplescrollbars.css", "addon/hint/show-hint.css", "addon/fold/foldgutter.css", "addon/display/fullscreen.css", "addon/dialog/dialog.css" })
            b.AddMarkupContent(2, $"<link rel=\"stylesheet\" href=\"/_content/Rms.Risk.Mango.Pivot.UI/codemirror/5.59.1/{asset}\">");
        foreach (var asset in new[]
        {
            "lib/codemirror.js", "mode/simple/simple.js", "mode/javascript/javascript.js",
            "addon/scroll/simplescrollbars.js", "addon/display/autorefresh.js", "addon/display/fullscreen.js",
            "addon/hint/show-hint.js", "addon/fold/foldcode.js", "addon/fold/foldgutter.js", "addon/fold/brace-fold.js",
            "addon/search/searchcursor.js", "addon/search/search.js", "addon/search/jump-to-line.js", "addon/dialog/dialog.js"
        })
            b.AddMarkupContent(2, $"<script src=\"/_content/Rms.Risk.Mango.Pivot.UI/codemirror/5.59.1/{asset}\"></script>");
        b.AddMarkupContent(2, "<script src=\"/scripts/utils.js\"></script>");
        b.CloseElement();
        b.OpenElement(3, "body");
        b.AddMarkupContent(4, "<h2>Aggregation editor / synthetic browser fixture</h2>");
        var aggregatePage = new Uri(Navigation.Uri).AbsolutePath.StartsWith("/user/aggregate", StringComparison.Ordinal);
        b.OpenComponent(5, aggregatePage ? typeof(global::Rms.Risk.Mango.Pages.User.Aggregate) : typeof(AggregationBrowserDemo));
        if (!aggregatePage) b.AddAttribute(6, nameof(AggregationBrowserDemo.JsonPivot), new Uri(Navigation.Uri).AbsolutePath == "/json-pivot");
        else
        {
            b.AddAttribute(6, nameof(DatabaseStr), DatabaseStr);
            b.AddAttribute(6, nameof(DatabaseInstanceStr), DatabaseInstanceStr);
            b.AddAttribute(6, nameof(CollectionStr), CollectionStr);
        }
        b.AddComponentRenderMode(new InteractiveServerRenderMode(prerender: false));
        b.CloseComponent();
        b.AddMarkupContent(7, "<script src=\"/_framework/blazor.web.js\"></script>");
        b.CloseElement();
        b.CloseElement();
    }
}

/// <summary>Synthetic interactive fixture, without database access or persisted keys.</summary>
public sealed class AggregationBrowserDemo : ComponentBase
{
    /// <summary>Real modal service used to verify accepted dialog results.</summary>
    [Inject] public IModalService Modal { get; set; } = null!;
    /// <summary>Exercises the saved JSON Pivot dialog with comments and unresolved placeholders.</summary>
    [Parameter] public bool JsonPivot { get; set; }
    private AggregationEditorState _state = AggregationDocument.Read("""
        [{"$match":{"active":true}},
         {"$group":{"_id":{"Desk":"$Desk","Book":"$Book"},"Total":{"$sum":{"$ifNull":["$amount",0]}},"Trades":{"$sum":1}}},
         {"$sort":{"Total":-1}},
         {"$facet":{"items":[{"$limit":3}],"totals":[{"$count":"total"}]}}]
        """, AggregationSyntax.Json, "trades");
    private int _started, _cancelled, _completed;
    private AggregationEditorState? _accepted;
    private async Task OpenPivot()
    {
        var parameters = new ModalParameters
        {
            { nameof(AggregationEditorDialog.Text), _accepted?.ExportedText ?? global::Tests.Rms.Risk.Mango.PivotUI.AggregationEditorTests.RhoPivotTemplate },
            { nameof(AggregationEditorDialog.Syntax), _accepted?.Syntax ?? AggregationSyntax.Json },
            { nameof(AggregationEditorDialog.Collection), "trades" },
            { nameof(AggregationEditorDialog.State), _accepted },
            { nameof(AggregationEditorDialog.Context), Context }
        };
        var modal = Modal.Show<AggregationEditorDialog>("Visual aggregation editor", parameters,
            new ModalOptions { HideCloseButton = true, DisableBackgroundCancel = true });
        var result = await modal.Result;
        if (!result.Cancelled && result.Data is AggregationEditorState state) _accepted = state;
    }
    private AggregationEditorContext Context => new()
    {
        Identity = "synthetic-browser-context",
        DiscoverFields = _ => Task.FromResult<IReadOnlyList<AggregationField>>(
            new AggregationField[] { new("Desk", "String", "fixture"), new("Book", "String", "fixture"), new("amount", "Double", "fixture") }
                .Concat(Enumerable.Range(0, 60).Select(i => new AggregationField("Observed.Field" + i, "String", "fixture"))).ToArray()),
        Preview = async (_, _, count, token) =>
        {
            _started++;
            await InvokeAsync(StateHasChanged);
            try { await Task.Delay(1500, token); }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                _cancelled++;
                await InvokeAsync(StateHasChanged);
                throw;
            }
            _completed++;
            await InvokeAsync(StateHasChanged);
            var docs = Enumerable.Range(0, count).Select(i => new BsonDocument
            {
                { "_id", new BsonDocument { { "Desk", "FX" }, { "Book", "Spot" } } },
                { "Total", 2000 + i }, { "Trades", 2 }, { "veryLargeString", new string('x', 100000) },
                { "manyItems", new BsonArray(Enumerable.Range(0, 10000)) }
            }).ToArray();
            return new(AggregationPreviewNode.Build(docs), true, AggregationFields.Observe(docs));
        }
    };
    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder b)
    {
        if (JsonPivot)
        {
            b.OpenComponent<CascadingBlazoredModal>(0);
            b.AddAttribute(1, "ChildContent", (RenderFragment)(content =>
            {
                content.OpenElement(0, "button");
                content.AddAttribute(1, "onclick", EventCallback.Factory.Create(this, OpenPivot));
                content.AddContent(2, "Open visual Pivot");
                content.CloseElement();
                content.OpenElement(3, "p");
                content.AddAttribute(4, "id", "accepted-syntax");
                content.AddContent(5, _accepted == null ? "Not accepted" : _accepted.Syntax.ToString());
                content.CloseElement();
                content.OpenElement(6, "pre");
                content.AddAttribute(7, "id", "accepted-source");
                content.AddContent(8, _accepted?.ExportedText);
                content.CloseElement();
            }));
            b.CloseComponent();
            return;
        }
        b.OpenElement(0, "p");
        b.AddAttribute(1, "id", "fixture-status");
        b.AddContent(2, $"Started: {_started}; Cancelled: {_cancelled}; Completed: {_completed}");
        b.CloseElement();
        b.OpenComponent<AggregationEditor>(3);
        b.AddAttribute(4, nameof(AggregationEditor.Value), _state);
        b.AddAttribute(5, nameof(AggregationEditor.ValueChanged), EventCallback.Factory.Create<AggregationEditorState>(this, state => _state = state));
        b.AddAttribute(6, nameof(AggregationEditor.Context), Context);
        b.CloseComponent();
    }
}
