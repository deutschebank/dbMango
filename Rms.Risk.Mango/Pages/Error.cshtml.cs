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
﻿using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.Diagnostics;

namespace Rms.Risk.Mango.Pages;

/// <summary>Page model showing the current request identifier for an error.</summary>
/// <param name="logger">Page logger.</param>
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
[IgnoreAntiforgeryToken]
public class ErrorModel(ILogger<ErrorModel> logger) : PageModel
{
    /// <summary>Gets or sets the request identifier.</summary>
    public string? RequestId { get; set; }

    /// <summary>Gets whether a request identifier is available.</summary>
    public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);

    // ReSharper disable once UnusedMember.Local
    private readonly ILogger<ErrorModel> _logger = logger;

    /// <summary>Populates the request identifier from the current activity or HTTP trace.</summary>
    public void OnGet()
    {
        RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier;
    }
}