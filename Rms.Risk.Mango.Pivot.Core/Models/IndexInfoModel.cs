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

/// <summary>A collection of MongoDB index descriptions.</summary>
public class IndexesInfoModel
{
    /// <summary>Gets or sets the index descriptions.</summary>
    public List<IndexInfoModel> Indexes { get; set; } = new();

    /// <summary>Extracts index descriptions from the first cursor batch.</summary>
    public static IndexesInfoModel FromBson(BsonDocument bsonDocument)
    {
        var model = new IndexesInfoModel();
        var indexesArray = bsonDocument["cursor"]["firstBatch"].AsBsonArray;

        foreach (var indexElement in indexesArray)
        {
            var indexDoc = indexElement.AsBsonDocument;
            var index = new IndexInfoModel
            {
                Version = indexDoc.Contains("v") ? indexDoc["v"].AsInt32 : 0,
                Key = indexDoc.Contains("key") && indexDoc["key"].IsBsonDocument
                    ? indexDoc["key"].AsBsonDocument.ToDictionary(k => k.Name, v => v.Value.ToString() ?? "")
                    : new(),
                Name = indexDoc.Contains("name") ? indexDoc["name"].AsString : string.Empty,
                ExpireAfterSeconds = indexDoc.Contains("expireAfterSeconds") ? indexDoc["expireAfterSeconds"].ToNullableInt32() : null
            };
            model.Indexes.Add(index);
        }

        return model;
    }

    /// <summary>Copies index descriptions from another model.</summary>
    public void CopyFrom(IndexesInfoModel source)
    {
        Indexes = source.Indexes.Select(index => index.Clone()).ToList();
    }

    /// <summary>Creates a copy with cloned index descriptions.</summary>
    public IndexesInfoModel Clone()
    {
        var clone = new IndexesInfoModel();
        clone.CopyFrom(this);
        return clone;
    }
}

/// <summary>Describes a MongoDB index.</summary>
public class IndexInfoModel
{
    /// <summary>Gets or sets the index format version.</summary>
    public int Version                    { get; set; }
    /// <summary>Gets or sets index key specifications.</summary>
    public Dictionary<string, string> Key { get; set; } = new();
    /// <summary>Gets or sets the index name.</summary>
    public string Name                    { get; set; } = string.Empty;
    /// <summary>Gets or sets the TTL expiration in seconds, if present.</summary>
    public int? ExpireAfterSeconds        { get; set; }

    /// <summary>Copies an index description, including its key map.</summary>
    public void CopyFrom(IndexInfoModel source)
    {
        Version            = source.Version;
        Key                = new(source.Key);
        Name               = source.Name;
        ExpireAfterSeconds = source.ExpireAfterSeconds;
    }

    /// <summary>Creates a copy of the index description.</summary>
    public IndexInfoModel Clone()
    {
        var clone = new IndexInfoModel();
        clone.CopyFrom(this);
        return clone;
    }
}

/// <summary>Helpers for converting BSON values.</summary>
public static class BsonExtensions
{
    /// <summary>Converts a BSON integer to a nullable integer, preserving BSON null.</summary>
    public static int? ToNullableInt32(this BsonValue value)
    {
        return value.IsBsonNull ? (int?)null : value.AsInt32;
    }
}
