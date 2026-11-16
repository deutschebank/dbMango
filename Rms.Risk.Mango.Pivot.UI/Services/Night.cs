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
﻿
// ReSharper disable InconsistentNaming
// ReSharper disable UnusedMember.Global

using System.Globalization;

namespace Rms.Risk.Mango.Pivot.UI.Services;

/// <summary>Dark-theme colors, responsive breakpoints, and font families.</summary>
public static class Night
{
    /// <summary>Primary background color.</summary>
    public const string Background             = "#27394f";
    /// <summary>Lighter background color.</summary>
    public const string BackgroundLight        = "#2e4057";
    /// <summary>Header text color.</summary>
    public const string Headers                = "#76c5fd";
    /// <summary>Border color.</summary>
    public const string Border                 = "#556880";
    /// <summary>Link color.</summary>
    public const string Link                   = "#45cbfd";
    /// <summary>Hovered link color.</summary>
    public const string LinkHover              = "#ffffff";
    /// <summary>Button background color.</summary>
    public const string ButtonBg               = "#1966b5";

    /// <summary>Blue palette color.</summary>
    public const string blue                   = "#1d5dc7";
    /// <summary>Indigo palette color.</summary>
    public const string indigo                 = "#6610f2";
    /// <summary>Purple palette color.</summary>
    public const string purple                 = "#6f42c1";
    /// <summary>Pink palette color.</summary>
    public const string pink                   = "#e83e8c";
    /// <summary>Red palette color.</summary>
    public const string red                    = "#840808";
    /// <summary>Orange palette color.</summary>
    public const string orange                 = "#904918";
    /// <summary>Yellow palette color.</summary>
    public const string yellow                 = "#904918";
    /// <summary>Green palette color.</summary>
    public const string green                  = "#015402";
    /// <summary>Teal palette color.</summary>
    public const string teal                   = "#147285";
    /// <summary>Cyan palette color.</summary>
    public const string cyan                   = "#2155a8";
    /// <summary>Theme replacement for the white palette color.</summary>
    public const string white                  = "#1d2a3b";
    /// <summary>Gray palette color.</summary>
    public const string gray                   = "#09121f";
    /// <summary>Dark-gray palette color.</summary>
    public const string gray_dark              = "#1a2633";
    /// <summary>Primary semantic color.</summary>
    public const string primary                = "#1d5dc7";
    /// <summary>Secondary semantic color.</summary>
    public const string secondary              = "#586d85";
    /// <summary>Success semantic color.</summary>
    public const string success                = "#016603";
    /// <summary>Information semantic color.</summary>
    public const string info                   = "#138397";
    /// <summary>Warning semantic color.</summary>
    public const string warning                = "#994d15";
    /// <summary>Danger semantic color.</summary>
    public const string danger                 = "#a10b0b";
    /// <summary>Light semantic color.</summary>
    public const string light                  = "#FFFFFF";
    /// <summary>Dark semantic color.</summary>
    public const string dark                   = "#121c29";
    /// <summary>Extra-small responsive breakpoint.</summary>
    public const string breakpoint_xs          = "0";
    /// <summary>Small responsive breakpoint.</summary>
    public const string breakpoint_sm          = "576px";
    /// <summary>Medium responsive breakpoint.</summary>
    public const string breakpoint_md          = "768px";
    /// <summary>Large responsive breakpoint.</summary>
    public const string breakpoint_lg          = "992px";
    /// <summary>Extra-large responsive breakpoint.</summary>
    public const string breakpoint_xl          = "1200px";
    /// <summary>Sans-serif font stack.</summary>
    public const string font_family_sans_serif = "Arial, sans_serif, \"Apple Color Emoji\", \"Segoe UI Emoji\", \"Segoe UI Symbol\"";
    /// <summary>Monospace font stack.</summary>
    public const string font_family_monospace  = "SFMono-Regular, Menlo, Monaco, Consolas, \"Liberation Mono\", \"Courier New\", monospace\"";

    /// <summary>
    /// Produces a string of the form 'rgba(r, g, b, alpha)' with random values for rgb and alpha > 0.3
    /// </summary>
    /// <returns></returns>
    public static string RandomColorString()
    {
        var random = new Random();

        var r = 1 + random.Next(byte.MaxValue);
        var g = 1 + random.Next(byte.MaxValue);
        var b = 1 + random.Next(byte.MaxValue);
        var a = 0.3 + random.NextDouble() * 0.7;
        
        if (a > 1.0)
            a = 1.0;
        if (a < 0.3)
            a = 0.3;

        return $"rgba({r}, {g}, {b}, {a.ToString(CultureInfo.InvariantCulture)})";
    }
}
