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
﻿using Rms.Risk.Mango.Pivot.Core.MongoDb;
using NjiAttribute = Newtonsoft.Json.JsonIgnoreAttribute;
using TjiAttribute = System.Text.Json.Serialization.JsonIgnoreAttribute;

namespace Rms.Risk.Mango.Pivot.Core.Models;

/// <summary>Configuration for pivot data sources and metadata refresh.</summary>
public class PivotSettings
{
    /// <summary>ClickHouse connection settings.</summary>
    public class ClickHouseSettings
    {

        /// <summary>Gets or sets the ClickHouse URL.</summary>
        public string ClickHouseUrl      { get; set; } = "";
        /// <summary>Gets or sets the ClickHouse database.</summary>
        public string ClickHouseDatabase { get; set; } = "";
        /// <summary>Gets or sets the ClickHouse user name.</summary>
        public string ClickHouseUser     { get; set; } = "";
        /// <summary>Gets or sets the ClickHouse password.</summary>
        public string ClickHousePassword { get; set; } = "";
    }

    /// <summary>Gets or sets the metadata reload interval in minutes.</summary>
    public int      ReloadIntervalMin    { get; set; }
    /// <summary>Gets or sets the collections to preload.</summary>
    public string[] PreloadedCollections { get; set; } = [];


    /// <summary>Gets or sets MongoDB connection configuration.</summary>
    public MongoDbConfigRecord? MongoDb { get; set; }
    /// <summary>Gets or sets ClickHouse connection configuration.</summary>
    public ClickHouseSettings?  BFG     { get; set; }

    /// <summary>Gets the configured ClickHouse URL, or an empty string.</summary>
    [Nji,Tji] public string ClickHouseUrl                   => BFG?.ClickHouseUrl      ?? "";
    /// <summary>Gets the configured ClickHouse database, or an empty string.</summary>
    [Nji,Tji] public string ClickHouseDatabase              => BFG?.ClickHouseDatabase ?? "";
    /// <summary>Gets the configured ClickHouse user, or an empty string.</summary>
    [Nji,Tji] public string ClickHouseUser                  => BFG?.ClickHouseUser     ?? "";
    /// <summary>Gets the configured ClickHouse password, or an empty string.</summary>
    [Nji,Tji] public string ClickHousePassword              => BFG?.ClickHousePassword ?? "";
}