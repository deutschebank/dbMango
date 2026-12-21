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
namespace Tests.Rms.Risk.Mango.Services;

[TestFixture]
internal class MarkdownRendererTests
{
    private readonly MarkdownRenderer _renderer = new();

    [Test]
    public void ToHtml_ReturnsEmptyForNullOrEmpty()
    {
        Assert.AreEqual("", _renderer.ToHtml(null));
        Assert.AreEqual("", _renderer.ToHtml(""));
    }

    [Test]
    public void ToHtml_RendersHeadingAndInlineFormatting()
    {
        var html = _renderer.ToHtml("# Title\n\nHello **world**");

        Assert.IsTrue(html.Contains("<h1"));
        Assert.IsTrue(html.Contains("Title"));
        Assert.IsTrue(html.Contains("<strong>world</strong>"));
    }

    [Test]
    public void ToMarkup_WrapsRenderedHtml()
    {
        var markup = _renderer.ToMarkup("`code`");

        Assert.IsTrue(markup.Value.Contains("<code>code</code>"));
    }

    [Test]
    public void CodeBlockToMarkup_RendersFencedCodeAndHandlesEmpty()
    {
        Assert.AreEqual("", _renderer.CodeBlockToMarkup(null).Value);
        Assert.AreEqual("", _renderer.CodeBlockToMarkup("").Value);

        var markup = _renderer.CodeBlockToMarkup("{ \"ok\": 1 }", "json");
        Assert.IsTrue(markup.Value.Contains("ok"));
    }
}
