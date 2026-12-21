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
using Rms.Risk.Mango.Interfaces;
using Rms.Risk.Mango.Pivot.UI.SchemaEditor;

namespace Rms.Risk.Mango.Services;

/// <summary>Versioned schema metadata commands; execution goes through the existing authorized/audited admin service.</summary>
public static class SchemaProjectStore
{
    /// <summary>The separate metadata identifier avoids changing legacy document-form schema semantics.</summary>
    public const string Id = "VisualSchema";

    /// <summary>Gets the metadata collection without inventing a Meta-Meta collection.</summary>
    public static string Collection(string collection) => collection.EndsWith("-Meta", StringComparison.Ordinal) ? collection : collection + "-Meta";

    /// <summary>Loads only existing metadata; this operation never creates collections.</summary>
    public static async Task<BsonDocument?> Load(IUserSession session, string database, string instance, string collection, CancellationToken token)
    {
        var metadata = Collection(collection);
        if (!(await session.GetCustomAdmin(database, instance).ListCollections(token)).Contains(metadata)) return null;
        var service = session.GetCustomMongoDbService(database, instance, metadata);
        await foreach (var doc in service.FindAsync(new BsonDocument("_id", Id), allowRetries: false, limit: 1, token: token))
            return doc;
        return null;
    }

    /// <summary>Builds a compare-and-swap update. A stale revision cannot overwrite an existing project.</summary>
    public static BsonDocument SaveCommand(string collection, BsonDocument schema, string? expectedRevision, string newRevision, DateTime utcNow)
    {
        var query = new BsonDocument { ["_id"] = Id, ["Revision"] = expectedRevision == null ? new BsonDocument("$exists", false) : expectedRevision };
        var record = new BsonDocument
        {
            ["Schema"] = SchemaEditorSession.Parse(SchemaEditorSession.Format(schema)),
            ["Revision"] = newRevision, ["LastModified"] = new BsonDateTime(utcNow), ["Dialect"] = "MongoDB"
        };
        return new BsonDocument
        {
            ["update"] = Collection(collection),
            ["updates"] = new BsonArray
            {
                new BsonDocument
                {
                    ["q"] = query, ["u"] = new BsonDocument("$set", record),
                    ["upsert"] = true, ["multi"] = false
                }
            }
        };
    }

    /// <summary>Rejects write failures, including compare-and-swap conflicts and write concern errors.</summary>
    public static void CheckSaved(BsonDocument response)
    {
        if (!response.TryGetValue("ok", out var ok) || !ok.ToBoolean() || response.Contains("writeConcernError")
            || response.TryGetValue("writeErrors", out var errors) && errors.AsBsonArray.Count > 0
            || !response.TryGetValue("n", out var count) || count.ToInt64() != 1)
            throw new InvalidOperationException("Schema was not saved. Reload before retrying; another user may have changed it. Server response: " + response.ToJson());
    }
}
