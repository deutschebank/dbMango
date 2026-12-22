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
﻿namespace Rms.Risk.Mango.Components.Commands;

/// <summary>Access category for a MongoDB command.</summary>
public enum CmdType
{
    /// <summary>Command hidden from normal selection.</summary>
    Hidden,
    /// <summary>Read-level command.</summary>
    Read,
    /// <summary>Write-level command.</summary>
    Write,
    /// <summary>Administrator-level command.</summary>
    Admin
}

/// <summary>Describes a MongoDB command's access category and display grouping.</summary>
/// <param name="_type">Command access category.</param>
/// <param name="_name">Command name.</param>
/// <param name="_group">Display group.</param>
public class MongoCommandAttribute(CmdType _type, string _name, string _group) : Attribute
{
    /// <summary>Gets the command access category.</summary>
    public CmdType Type => _type;
    /// <summary>Gets the command name.</summary>
    public string  Name => _name;
    /// <summary>Gets the display group.</summary>
    public string  Group => _group;
}