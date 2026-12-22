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
﻿using Rms.Risk.Mango.Interfaces;

namespace Rms.Risk.Mango.Services;

/// <summary>Maintains the application's registered menu items.</summary>
public class MenuService : IMenuService
{
    private static readonly List<MenuItem> _menuItems = new();

    /// <inheritdoc />
    public void AddMenuItem(string menu, string title, string url)
    {
        _menuItems.Add( new ( menu, title, url ) );
    }

    /// <inheritdoc />
    public List<MenuItem> Get(string menu)
        => _menuItems.Where( x => x.Menu == menu ).ToList();

    /// <inheritdoc />
    public List<string> GetMenus()
        => _menuItems
           .Select(x => x.Menu)
           .Distinct()
           .OrderBy(x =>x)
           .ToList()
    ;

}
