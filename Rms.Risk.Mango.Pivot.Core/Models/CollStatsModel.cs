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

namespace Rms.Risk.Mango.Pivot.Core.Models;

/// <summary>Collection statistics returned by MongoDB.</summary>
public class CollStatsModel
{
    /// <summary>Gets or sets whether the collection is sharded.</summary>
    public bool                              Sharded      { get; set; }
    /// <summary>Gets or sets whether the collection is capped.</summary>
    public bool                              Capped       { get; set; }
    /// <summary>Gets or sets WiredTiger collection statistics.</summary>
    public CollStatsData                     WiredTiger   { get; set; } = new();
    /// <summary>Gets or sets storage-engine statistics by index name.</summary>
    public Dictionary<string, CollStatsData> IndexDetails { get; set; } = new();

    // New fields added based on the provided JSON structure
    /// <summary>Gets or sets the collection namespace.</summary>
    public string Ns                           { get; set; } = string.Empty;
    /// <summary>Gets or sets the document count.</summary>
    public long Count                          { get; set; }
    /// <summary>Gets or sets the logical data size.</summary>
    public long Size                           { get; set; }
    /// <summary>Gets or sets allocated collection storage.</summary>
    public long StorageSize                    { get; set; }
    /// <summary>Gets or sets total index storage.</summary>
    public long TotalIndexSize                 { get; set; }
    /// <summary>Gets or sets total collection and index storage.</summary>
    public long TotalSize                      { get; set; }
    /// <summary>Gets or sets index sizes by name.</summary>
    public Dictionary<string, long> IndexSizes { get; set; } = new();
    /// <summary>Gets or sets the average document size.</summary>
    public double AvgObjSize                   { get; set; }
    /// <summary>Gets or sets the maximum size for a capped collection.</summary>
    public long MaxSize                        { get; set; }
    /// <summary>Gets or sets the index count.</summary>
    public int NIndexes                        { get; set; }
    /// <summary>Gets or sets the reported size scale factor.</summary>
    public int ScaleFactor                     { get; set; }
    /// <summary>Gets or sets the chunk count.</summary>
    public int NChunks                         { get; set; }

    /// <summary>Deserializes statistics from JSON, returning an empty model on failure.</summary>
    public static CollStatsModel FromJson(string json)
    {
        try
        {
            var options = new System.Text.Json.JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                DefaultIgnoreCondition      = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
                AllowTrailingCommas         = true
            };
            return System.Text.Json.JsonSerializer.Deserialize<CollStatsModel>(json, options) ?? new();
        }
        catch
        {
            // Log the exception if necessary
            return new ();
        }
    }
}

/// <summary>WiredTiger storage-engine statistics for a collection or index.</summary>
public class CollStatsData
{
    /// <summary>Gets or sets storage-engine metadata.</summary>
    public Metadata Metadata                         { get; set; } = new();
    /// <summary>Gets or sets the engine creation configuration.</summary>
    public string CreationString                     { get; set; } = "";
    /// <summary>Gets or sets the storage object type.</summary>
    public string Type                               { get; set; } = "";
    /// <summary>Gets or sets the storage object URI.</summary>
    public string Uri                                { get; set; } = "";
    /// <summary>Gets or sets LSM statistics.</summary>
    public Dictionary<string, ulong>? LSM            { get; set; }
    /// <summary>Gets or sets autocommit statistics.</summary>
    public Dictionary<string, ulong>? Autocommit     { get; set; }
    /// <summary>Gets or sets backup statistics.</summary>
    public Dictionary<string, ulong>? Backup         { get; set; }
    /// <summary>Gets or sets block manager statistics.</summary>
    public Dictionary<string, ulong>? BlockManager   { get; set; }
    /// <summary>Gets or sets B-tree statistics.</summary>
    public Dictionary<string, ulong>? Btree          { get; set; }
    /// <summary>Gets or sets cache statistics.</summary>
    public Dictionary<string, ulong>? Cache          { get; set; }
    /// <summary>Gets or sets cache walk statistics.</summary>
    public Dictionary<string, ulong>? CacheWalk      { get; set; }
    /// <summary>Gets or sets checkpoint statistics.</summary>
    public Dictionary<string, ulong>? Checkpoint     { get; set; }
    /// <summary>Gets or sets compression statistics.</summary>
    public Dictionary<string, ulong>? Compression    { get; set; }
    /// <summary>Gets or sets cursor statistics.</summary>
    public Dictionary<string, ulong>? Cursor         { get; set; }
    /// <summary>Gets or sets reconciliation statistics.</summary>
    public Dictionary<string, ulong>? Reconciliation { get; set; }
    /// <summary>Gets or sets session statistics.</summary>
    public Dictionary<string, ulong>? Session        { get; set; }
    /// <summary>Gets or sets transaction statistics.</summary>
    public Dictionary<string, ulong>? Transaction    { get; set; }
}

/// <summary>Storage-engine metadata for collection statistics.</summary>
public class Metadata
{
    /// <summary>Gets or sets the storage format version.</summary>
    public int FormatVersion { get; set; }
}