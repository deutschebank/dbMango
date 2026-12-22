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
using Rms.Risk.Mango.Pivot.UI.Services;

namespace Tests.Rms.Risk.Mango.PivotUI;

[TestFixture]
internal class JsonHtmlFormatterTests
{
    [Test]
    public void ToHtml_EmptyInputReturnsEmptyPre()
    {
        Assert.That(JsonHtmlFormatter.ToHtml(" "), Is.EqualTo("<pre></pre>"));
    }

    [Test]
    public void ToHtml_FormatsObjectValuesWithTypeColors()
    {
        var html = JsonHtmlFormatter.ToHtml("{\"name\":\"dbMango\",\"count\":2,\"enabled\":true}");

        Assert.That(html, Does.StartWith("<pre>{"));
        Assert.That(html, Does.Contain("\"name\""));
        Assert.That(html, Does.Contain("dbMango"));
        Assert.That(html, Does.Contain("#00d700"));
    }

    [Test]
    public void ToHtml_FormatsRootArray()
    {
        var html = JsonHtmlFormatter.ToHtml("[{\"stage\":\"IXSCAN\"}]");

        Assert.That(html, Does.StartWith("<pre>["));
        Assert.That(html, Does.Contain("IXSCAN"));
    }

    [Test]
    public void ToHtml_InvalidJsonHtmlEncodesOriginalText()
    {
        var html = JsonHtmlFormatter.ToHtml("<invalid>");

        Assert.That(html, Is.EqualTo("<pre>&lt;invalid&gt;</pre>"));
    }
}
