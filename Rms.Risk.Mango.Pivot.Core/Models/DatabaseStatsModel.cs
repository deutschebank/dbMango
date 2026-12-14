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

namespace Rms.Risk.Mango.Services.Models;

/// <summary>Database statistics grouped by the raw shard response name.</summary>
public class DatabaseStatsModel
{
    /// <summary>Gets or sets the per-shard statistics.</summary>
    public        Dictionary<string, DatabaseStatsRaw> Raw { get; set; } = new();

    /// <summary>Extracts per-shard statistics from a database statistics response.</summary>
    public static DatabaseStatsModel FromBson(BsonDocument res)
    {
        var model = new DatabaseStatsModel();

        // Check if "raw" exists and is a document
        if (res.Contains("raw") && res["raw"].IsBsonDocument)
        {
            var rawDoc = res["raw"].AsBsonDocument;
            foreach (var element in rawDoc.Elements)
            {
                // Each element's value is a BsonDocument representing DatabaseStatsRaw
                if (element.Value.IsBsonDocument)
                {
                    var statsRaw = DatabaseStatsRaw.FromBson(element.Value.AsBsonDocument);
                    model.Raw[element.Name] = statsRaw;
                }
            }
        }

        return model;
    }
}

/// <summary>Statistics from one MongoDB database statistics response.</summary>
public class DatabaseStatsRaw
{
    /// <summary>Extracts known statistics from a BSON response.</summary>
    public static DatabaseStatsRaw FromBson(BsonDocument doc) =>
        new()
        {
            Db                   = doc.GetValue("db",                   "").AsString,
            Collections          = doc.GetValue("collections",          0).ToInt32(),
            Views                = doc.GetValue("views",                0).ToInt32(),
            Objects              = doc.GetValue("objects",              0L).ToInt64(),
            AvgObjSize           = doc.GetValue("avgObjSize",           0.0).ToDouble(),
            DataSize             = doc.GetValue("dataSize",             0.0).ToDouble(),
            StorageSize          = doc.GetValue("storageSize",          0.0).ToDouble(),
            FreeStorageSize      = doc.GetValue("freeStorageSize",      0.0).ToDouble(),
            Indexes              = doc.GetValue("indexes",              0).ToInt32(),
            IndexSize            = doc.GetValue("indexSize",            0.0).ToDouble(),
            IndexFreeStorageSize = doc.GetValue("indexFreeStorageSize", 0.0).ToDouble(),
            TotalSize            = doc.GetValue("totalSize",            0.0).ToDouble(),
            TotalFreeStorageSize = doc.GetValue("totalFreeStorageSize", 0.0).ToDouble(),
            ScaleFactor          = doc.GetValue("scaleFactor",          0).ToInt32(),
            FsUsedSize           = doc.GetValue("fsUsedSize",           0.0).ToDouble(),
            FsTotalSize          = doc.GetValue("fsTotalSize",          0.0).ToDouble(),
            Ok                   = doc.GetValue("ok",                   0.0).ToDouble()
        };

    /// <summary>Gets or sets the database name.</summary>
    public string Db { get; set; } = string.Empty;
    /// <summary>Gets or sets the collection count.</summary>
    public int Collections { get; set; }
    /// <summary>Gets or sets the view count.</summary>
    public int Views { get; set; }
    /// <summary>Gets or sets the document count.</summary>
    public long Objects { get; set; }
    /// <summary>Gets or sets the average document size.</summary>
    public double AvgObjSize { get; set; }
    /// <summary>Gets or sets the logical data size.</summary>
    public double DataSize { get; set; }
    /// <summary>Gets or sets the allocated collection storage.</summary>
    public double StorageSize { get; set; }
    /// <summary>Gets or sets reusable collection storage.</summary>
    public double FreeStorageSize { get; set; }
    /// <summary>Gets or sets the index count.</summary>
    public int Indexes { get; set; }
    /// <summary>Gets or sets allocated index storage.</summary>
    public double IndexSize { get; set; }
    /// <summary>Gets or sets reusable index storage.</summary>
    public double IndexFreeStorageSize { get; set; }
    /// <summary>Gets or sets total collection and index storage.</summary>
    public double TotalSize { get; set; }
    /// <summary>Gets or sets total reusable storage.</summary>
    public double TotalFreeStorageSize { get; set; }
    /// <summary>Gets or sets the size scale factor.</summary>
    public int ScaleFactor { get; set; }
    /// <summary>Gets or sets used filesystem space.</summary>
    public double FsUsedSize { get; set; }
    /// <summary>Gets or sets total filesystem space.</summary>
    public double FsTotalSize { get; set; }
    /// <summary>Gets or sets the MongoDB command status.</summary>
    public double Ok { get; set; }


}