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
using Rms.Risk.Mango.Pivot.Core.MongoDb;

namespace Rms.Risk.Mango;

/// <summary>Application settings for database access, audit and support links.</summary>
public class DbMangoSettings
{
    /// <summary>Enables new disruptive member/router command tasks; admin access and task validation are still required.</summary>
    public bool EnableExpertCommandTasks { get; set; }
    /// <summary>Gets or sets the Oracle connection settings.</summary>
    public OracleConnectionSettings OracleConnectionSettings { get; set; } = new();
    /// <summary>Gets or sets the default operation timeout.</summary>
    public TimeSpan?                DefaultTimeout           { get; set; }
    /// <summary>Gets or sets the hierarchy identifier.</summary>
    public int                      HierarchyId              { get; set; } = 8;
    /// <summary>Gets or sets the application instance name.</summary>
    public string                   InstanceName             { get; set; } = "dbMango";
    /// <summary>Gets or sets whether audit logs are stored in Oracle.</summary>
    public bool                     AuditLogsInOracle        { get; set; }
    /// <summary>Gets or sets the onboarding database name.</summary>
    public string                   OnboardingDatabaseName   { get; set; } = "System";
    /// <summary>Gets or sets the audit retention period in days.</summary>
    public int                      AuditExpireDays          { get; set; } = 365;
    /// <summary>Gets or sets MongoDB connection and operation settings.</summary>
    public MongoDbSettings          Settings                 { get; set; } = new();
    /// <summary>Gets or sets whether database-specific overrides are enabled.</summary>
    public bool                     EnableDatabaseOverrides  { get; set; }
    /// <summary>Gets or sets the MongoDB documentation URL.</summary>
    public string?                  MongoDbDocUrl            { get; set; }
    /// <summary>Gets or sets the proxy URL for MongoDB documentation.</summary>
    public string?                  MongoDbDocProxyUrl       { get; set; }
    /// <summary>Gets or sets the access request URL.</summary>
    public string                   RequestAccessURL         { get; set; } = "";
    /// <summary>Gets or sets the access request link label.</summary>
    public string                   RequestAccessLabel       { get; set; } = "";
    /// <summary>Gets or sets the support link label.</summary>
    public string                   SupportLinkLabel         { get; set; } = "";
    /// <summary>Gets or sets the support link URL.</summary>
    public string                   SupportLinkUrl           { get; set; } = "";
}