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
﻿using Markdig;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Rms.Risk.Mango.Services;

/// <summary>Configures Markdown link handling for application documentation.</summary>
public static class MarkdownPipelineBuilderExtensions
{
    /// <summary>Returns whether a URL does not start with an HTTP or HTTPS scheme.</summary>
    public static bool IsLocalUrl(string url) => !url.StartsWith("http://") && !url.StartsWith("https://");

    /// <summary>Rewrites local Markdown links and opens external links in a new tab.</summary>
    public static MarkdownPipelineBuilder UseLocalUrlHandler(this MarkdownPipelineBuilder pipeline)
    {
        pipeline.DocumentProcessed += document =>
        {
            foreach (var link in document.Descendants<LinkInline>())
            {
                if (link.Url == null)
                    continue;

                if (link.IsImage || link.Url.StartsWith('#'))
                    continue;

                if (link.Url.StartsWith("/"))
                {
                    link.GetAttributes().AddPropertyIfNotExist("target", "_blank");
                }
                else if (IsLocalUrl(link.Url))
                {
                    var suffixStart = link.Url.IndexOfAny(['#', '?']);
                    var path = suffixStart < 0 ? link.Url : link.Url[..suffixStart];
                    if (path.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
                    {
                        var suffix = suffixStart < 0 ? "" : link.Url[suffixStart..];
                        var name = Path.GetFileNameWithoutExtension(path);
                        var route = name.StartsWith("afh-", StringComparison.OrdinalIgnoreCase) ? "/doc/afh/" : "/doc/";
                        link.Url = $"{route}{name}{suffix}";
                    }
                }
                else
                {
                    link.GetAttributes().AddPropertyIfNotExist("target", "_blank");
                }
            }
        };
        return pipeline;
    }
}
