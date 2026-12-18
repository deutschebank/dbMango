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
using MongoDB.Bson;
using Rms.Risk.Mango.Pivot.UI.SchemaEditor;

namespace Rms.Risk.Mango.Services;

/// <summary>Builds bounded-result, read-only validation pipelines using the target server's BSON semantics.</summary>
public static class SchemaValidation
{
    /// <summary>Counts tested/invalid documents and returns at most twenty invalid identities, never entire documents.</summary>
    public static string Pipeline(BsonDocument schema, BsonDocument scope, int? sampleSize)
    {
        var errors = SchemaKeywords.CheckNative(schema);
        if (errors.Count != 0) throw new FormatException(string.Join(Environment.NewLine, errors));
        var pipeline = MongoDB.Bson.Serialization.BsonSerializer.Deserialize<BsonArray>(SchemaDiscovery.Pipeline(scope, sampleSize));
        pipeline.Add(new BsonDocument("$facet", new BsonDocument
        {
            ["tested"] = new BsonArray { new BsonDocument("$count", "count") },
            ["invalid"] = new BsonArray
            {
                new BsonDocument("$match", new BsonDocument("$nor", new BsonArray { new BsonDocument("$jsonSchema", schema) })),
                new BsonDocument("$count", "count")
            },
            ["identities"] = new BsonArray
            {
                new BsonDocument("$match", new BsonDocument("$nor", new BsonArray { new BsonDocument("$jsonSchema", schema) })),
                new BsonDocument("$limit", 20),
                new BsonDocument("$project", new BsonDocument("_id", 1))
            }
        }));
        return pipeline.ToJson();
    }
}
