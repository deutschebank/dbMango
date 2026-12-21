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

using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Markdig;
using Markdown.ColorCode;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Rms.Risk.Mango.Pages.Doc;
using Rms.Risk.Mango.Language;
using Rms.Risk.Mango.Language.AfhEditorAnalysis;
using Rms.Risk.Mango.Services;

namespace Tests.Rms.Risk.Mango;

[TestFixture]
internal class DocumentationBookTests
{
    private static string SourceFile([CallerFilePath] string path = "") => path;
    private static readonly string Docs = Path.GetFullPath(Path.Combine(
        Path.GetDirectoryName(SourceFile())!, "..", "Rms.Risk.Mango", "wwwroot", "docs"));

    private static MarkdownPipeline Pipeline() => new MarkdownPipelineBuilder()
        .UseAdvancedExtensions()
        .UseDiagrams()
        .UseLocalUrlHandler()
        .UseColorCode()
        .Build();

    public static IEnumerable<TestCaseData> ExamplePairs()
    {
        foreach (var file in Directory.GetFiles(Docs, "afh-*.md"))
        {
            var index = 0;
            foreach (var line in File.ReadLines(file))
            {
                var match = Regex.Match(line, @"^\| `(?<afh>[^`]+)` \| `(?<json>[\[{][^`]+)` \|$");
                if (match.Success)
                    yield return new TestCaseData(match.Groups["afh"].Value, match.Groups["json"].Value)
                        .SetName($"{Path.GetFileNameWithoutExtension(file)} example {++index}");
            }
        }
    }

    [TestCaseSource(nameof(ExamplePairs))]
    public void DocumentedAfhProducesDocumentedJson(string afh, string json)
    {
        var completeScript = afh.StartsWith("FROM ", StringComparison.Ordinal);
        var script = completeScript ? afh : $"FROM \"collection\" PIPELINE {{ {afh} }}";
        var expected = JsonNode.Parse(completeScript ? json : $"[{json}]");
        var actual = LanguageParser.ParseScriptToAST(script).AsJson();
        Assert.That(JsonNode.DeepEquals(actual, expected), Is.True, actual?.ToJsonString());
    }

    [Test]
    public void EveryStageHasOneDiagramAndRequiredSections()
    {
        var contents = File.ReadAllText(Path.Combine(Docs, "afh-contents.md"));
        foreach (var keyword in AfhStageCatalog.Stages.Keys.Append("FROM"))
        {
            var name = $"afh-{keyword.ToLowerInvariant()}.md";
            var path = Path.Combine(Docs, name);
            Assert.That(File.Exists(path), Is.True, name);
            Assert.That(contents, Does.Contain($"({name})"));
            var text = File.ReadAllText(path);
            Assert.That(Regex.Matches(text, "```mermaid"), Has.Count.EqualTo(1), name);
            Assert.That(text, Does.Contain("flowchart LR"), name);
            foreach (var heading in new[] { "Syntax diagram", "Overview", "Syntax and MongoDB mapping", "Usage examples" })
                Assert.That(text, Does.Contain($"## {heading}"), $"{name}: {heading}");
            Assert.That(text, Does.Contain("| AFH | MongoDB JSON |"), name);
        }
    }

    [Test]
    public void FormattedPipelineBlocksAgreeWithComparisonTables()
    {
        foreach (var file in Directory.GetFiles(Docs, "afh-*.md"))
        {
            var text = File.ReadAllText(file);
            foreach (System.Text.RegularExpressions.Match block in Regex.Matches(text, @"```text\r?\n(?<afh>FROM [\s\S]*?)\r?\n```"))
            {
                var afh = block.Groups["afh"].Value;
                if (afh.Contains("<source>"))
                    continue;
                var actual = LanguageParser.ParseScriptToAST(afh).AsJson();
                var scripts = Regex.Matches(text, @"^\| `FROM [^`]+` \| `(?<json>\[[^`]+)` \|\r?$", RegexOptions.Multiline);
                Assert.That(scripts.Cast<System.Text.RegularExpressions.Match>().Any(row =>
                    JsonNode.DeepEquals(actual, JsonNode.Parse(row.Groups["json"].Value))), Is.True, file);
            }
        }
    }

    [Test]
    public void BookLinksAndAnchorsResolve()
    {
        var pipeline = Pipeline();
        foreach (var file in Directory.GetFiles(Docs, "afh-*.md").Append(Path.Combine(Docs, "index.md")))
        {
            foreach (System.Text.RegularExpressions.Match match in Regex.Matches(File.ReadAllText(file), @"\[[^\]]+\]\((?<url>[^)]+)\)"))
            {
                var url = match.Groups["url"].Value;
                if (url.StartsWith('/') || Uri.TryCreate(url, UriKind.Absolute, out _))
                    continue;
                var parts = url.Split('#', 2);
                var target = parts[0].Length == 0 ? file : Path.Combine(Docs, parts[0]);
                Assert.That(File.Exists(target), Is.True, $"{file}: {url}");
                if (parts.Length == 2)
                {
                    var html = Markdig.Markdown.ToHtml(File.ReadAllText(target), pipeline);
                    Assert.That(html, Does.Contain($"id=\"{parts[1]}\""), $"{file}: {url}");
                }
            }
        }
    }

    [Test]
    public void MermaidFencesRemainRenderableAlongsideHighlightedCode()
    {
        const string markdown = "```mermaid\nflowchart LR\n  a --> b\n```\n\n```csharp\nvar x = 1;\n```";
        var html = Markdig.Markdown.ToHtml(markdown, Pipeline());
        Assert.That(html, Does.Contain("class=\"mermaid\""));
        Assert.That(html, Does.Contain("flowchart LR"));
        Assert.That(html, Does.Not.Contain("language-mermaid"));
        Assert.That(html, Does.Contain("var"));
    }

    [TestCase("[Window](afh-window.md#syntax-diagram)", "/doc/afh/afh-window#syntax-diagram")]
    [TestCase("[Book](afh-contents.md?mode=read#stage-reference)", "/doc/afh/afh-contents?mode=read#stage-reference")]
    [TestCase("[Documentation](index.md)", "/doc/index")]
    [TestCase("[Here](#usage-examples)", "#usage-examples")]
    [TestCase("![Image](images/logo.svg)", "images/logo.svg")]
    [TestCase("[Mail](mailto:help@example.com)", "mailto:help@example.com")]
    public void MarkdownNavigationPreservesAnchorsAndNonDocumentTargets(string markdown, string target)
    {
        var html = Markdig.Markdown.ToHtml(markdown, Pipeline());
        Assert.That(html, Does.Contain($"\"{target}\""));
    }

    [Test]
    public void AfhSidebarLinksEveryBookChapterAndOnlyBookChapters()
    {
        var index = File.ReadAllText(Path.Combine(Docs, "afh-index.md"));
        var links = Regex.Matches(index, @"\]\((?<file>[^)]+)\)")
            .Select(match => match.Groups["file"].Value).ToArray();
        var chapters = Directory.GetFiles(Docs, "afh-*.md")
            .Select(Path.GetFileName).Where(name => name != "afh-index.md").ToArray();
        Assert.That(links, Is.EquivalentTo(chapters));
        var html = Markdig.Markdown.ToHtml(index, Pipeline());
        Assert.That(html, Does.Not.Contain("<table"));
        Assert.That(html, Does.Contain("href=\"/doc/afh/afh-contents\""));
    }

    [TestCase("", "AFH book: contents")]
    [TestCase("afh-limit", "LIMIT: keep leading documents")]
    [TestCase("afh-expressions", "AFH expression syntax")]
    [NonParallelizable]
    public async Task AfhReaderUsesBookSidebarAndRequestedOrDefaultChapter(string fileName, string heading)
    {
        var originalDirectory = Directory.GetCurrentDirectory();
        try
        {
            Directory.SetCurrentDirectory(Path.GetFullPath(Path.Combine(Docs, "..", "..")));
            var services = new ServiceCollection()
                .AddLogging()
                .AddSingleton(Mock.Of<IJSRuntime>())
                .AddSingleton<IMarkdownRenderer, MarkdownRenderer>();
            await using var provider = services.BuildServiceProvider();
            await using var renderer = new HtmlRenderer(provider,
                provider.GetRequiredService<Microsoft.Extensions.Logging.ILoggerFactory>());
            var html = await renderer.Dispatcher.InvokeAsync(async () =>
            {
                var component = await renderer.RenderComponentAsync<AfhDoc>(ParameterView.FromDictionary(
                    new Dictionary<string, object?> { [nameof(AfhDoc.FileName)] = fileName }));
                return component.ToHtmlString();
            });
            Assert.That(html, Does.Contain(heading));
            Assert.That(html, Does.Contain("href=\"/doc/afh/afh-window\""));
            Assert.That(html, Does.Not.Contain("Onboarding"));
            Assert.That(html, Does.Not.Contain("Deployment"));
        }
        finally
        {
            Directory.SetCurrentDirectory(originalDirectory);
        }
    }
}
