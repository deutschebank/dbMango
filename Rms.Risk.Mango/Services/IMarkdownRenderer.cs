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
using Microsoft.AspNetCore.Components;

namespace Rms.Risk.Mango.Services;

/// <summary>Renders Markdown text into HTML and Blazor <see cref="MarkupString"/> values using the application's shared pipeline.</summary>
public interface IMarkdownRenderer
{
    /// <summary>Converts Markdown text to HTML.</summary>
    string ToHtml(string? markdown);

    /// <summary>Converts Markdown text to a Blazor <see cref="MarkupString"/>.</summary>
    MarkupString ToMarkup(string? markdown);

    /// <summary>Renders a fenced code block as a Blazor <see cref="MarkupString"/>.</summary>
    MarkupString CodeBlockToMarkup(string? code, string language = "json");
}
