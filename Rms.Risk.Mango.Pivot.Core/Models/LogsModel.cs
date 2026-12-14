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
﻿using MongoDB.Bson;

namespace Rms.Risk.Mango.Pivot.Core.Models;

/// <summary>A structured MongoDB server log record.</summary>
public class LogRecordModel
{

    /// <summary>Gets or sets the UTC log timestamp.</summary>
    public DateTime      Time         { get; set; } 
    /// <summary>Gets or sets the severity.</summary>
    public string        Severity     { get; set; }  = string.Empty;
    /// <summary>Gets or sets the log category.</summary>
    public string        Category     { get; set; }  = string.Empty;
    /// <summary>Gets or sets the log record identifier.</summary>
    public long          Id           { get; set; } 
    /// <summary>Gets or sets the service name.</summary>
    public string        Svc          { get; set; }  = string.Empty;
    /// <summary>Gets or sets the execution context.</summary>
    public string        Ctx          { get; set; }  = string.Empty;
    /// <summary>Gets or sets the message.</summary>
    public string        Msg          { get; set; }  = string.Empty;
    /// <summary>Gets or sets structured message attributes, if present.</summary>
    public BsonDocument? Attr         { get; set; }

    /// <summary>Extracts a structured log record from BSON.</summary>
    public static LogRecordModel FromBson(BsonDocument doc) =>
        new ()
        {
            Time     = doc.Contains("t")    ? doc["t"].ToUniversalTime() : default,
            Severity = doc.Contains("s")    ? doc["s"].AsString          : string.Empty,
            Category = doc.Contains("c")    ? doc["c"].AsString          : string.Empty,
            Id       = doc.Contains("id")   ? doc["id"].ToInt64()        : 0L,
            Svc      = doc.Contains("svc")  ? doc["svc"].AsString        : string.Empty,
            Ctx      = doc.Contains("ctx")  ? doc["ctx"].AsString        : string.Empty,
            Msg      = doc.Contains("msg")  ? doc["msg"].AsString        : string.Empty,
            Attr     = doc.Contains("attr") ? doc["attr"].AsBsonDocument : null
        };
}