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

namespace Rms.Risk.Mango.Pivot.UI.Forms;

/// <summary>Shared base class providing common label, icon, CSS class, enabled state, and DOM ID for form field controls.</summary>
public abstract class FormFieldBase : ComponentBase
{
    /// <summary>Unique DOM element identifier linking the field label to its input.</summary>
    protected string FieldId { get; } = $"h{Random.Shared.Next():X8}";

    /// <summary>Gets or sets the field label.</summary>
    [Parameter] public string  Name        { get; set; } = "";
    /// <summary>Gets or sets the optional input placeholder text.</summary>
    [Parameter] public string? Placeholder { get; set; } = "";
    /// <summary>Gets or sets the optional icon CSS class prepended to the input.</summary>
    [Parameter] public string? Icon        { get; set; }
    /// <summary>Gets or sets whether the control is enabled.</summary>
    [Parameter] public bool    Enabled     { get; set; } = true;
    /// <summary>Gets or sets additional CSS classes applied to the outer form group.</summary>
    [Parameter] public string  Class       { get; set; } = "";
}
