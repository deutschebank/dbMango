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
using Markdig;
using Markdown.ColorCode;
using Microsoft.AspNetCore.Components;

namespace Rms.Risk.Mango.Services;

/// <summary>Shared Markdig-based Markdown renderer configured with advanced extensions, diagrams, local URLs, and syntax highlighting.</summary>
public class MarkdownRenderer : IMarkdownRenderer
{
    private readonly MarkdownPipeline _pipeline = new MarkdownPipelineBuilder()
        .UseAdvancedExtensions()
        .UseDiagrams()
        .UseLocalUrlHandler()
        .UseColorCode()
        .Build();

    /// <inheritdoc />
    public string ToHtml(string? markdown)
    {
        if (string.IsNullOrEmpty(markdown))
            return "";

        return Markdig.Markdown.ToHtml(markdown, _pipeline);
    }

    /// <inheritdoc />
    public MarkupString ToMarkup(string? markdown)
        => new(ToHtml(markdown));

    /// <inheritdoc />
    public MarkupString CodeBlockToMarkup(string? code, string language = "json")
    {
        if (string.IsNullOrEmpty(code))
            return new("");

        var md = $"```{language}\n{code}\n```";
        return new(ToHtml(md));
    }
}
