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
using System.Collections;
using MongoDB.Bson;
using MongoDB.Bson.IO;
using MongoDB.Bson.Serialization;

namespace Rms.Risk.Mango.Services;

/// <summary>Shared BSON and JSON parsing, formatting, and CLR-to-BSON conversion helpers.</summary>
public static class BsonJsonHelper
{
    /// <summary>Shared indented JSON writer settings.</summary>
    public static readonly JsonWriterSettings IndentedSettings = new() { Indent = true };

    /// <summary>Formats a BSON document as indented JSON, or returns an empty string when null.</summary>
    public static string ToIndentedJson(BsonDocument? document)
        => document == null
            ? ""
            : document.ToJson(IndentedSettings);

    /// <summary>Formats a sequence of BSON documents as indented JSON, or returns an empty string when null.</summary>
    public static string ToIndentedJson(IEnumerable<BsonDocument>? documents)
        => documents == null
            ? ""
            : documents.ToJson(IndentedSettings);

    /// <summary>Attempts to parse a JSON string into a <see cref="BsonDocument"/>.</summary>
    public static bool TryParseDocument(string? json, out BsonDocument? document)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            document = null;
            return false;
        }

        return BsonDocument.TryParse(json, out document);
    }

    /// <summary>Deserializes a JSON array string into a <see cref="BsonArray"/>.</summary>
    public static BsonArray ParseDocumentArray(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];

        return BsonSerializer.Deserialize<BsonArray>(json);
    }

    /// <summary>Parses either a single JSON object or a JSON array of objects into a list of <see cref="BsonDocument"/>.</summary>
    public static List<BsonDocument> ParseDocuments(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];

        var trimmed = json.TrimStart();
        if (trimmed.StartsWith('['))
        {
            var array = BsonSerializer.Deserialize<BsonArray>(trimmed);
            var docs  = new List<BsonDocument>(array.Count);

            foreach (var item in array)
            {
                if (item is not BsonDocument doc)
                    throw new FormatException("All elements in the JSON array must be JSON objects.");

                docs.Add(doc);
            }

            return docs;
        }

        return [BsonDocument.Parse(trimmed)];
    }

    /// <summary>Recursively converts CLR primitives, dictionaries, and enumerables into a <see cref="BsonValue"/>.</summary>
    public static BsonValue ToBsonValue(object? value)
    {
        if (value == null)
            return BsonNull.Value;

        if (value is BsonValue bsonValue)
            return bsonValue;

        if (value is string s)
            return new BsonString(s);

        if (value is IDictionary<string, object?> genericDict)
            return ToBsonDocument(genericDict);

        if (value is IDictionary nonGenericDict)
        {
            var doc = new BsonDocument();
            foreach (DictionaryEntry entry in nonGenericDict)
            {
                var key = entry.Key?.ToString();
                if (!string.IsNullOrEmpty(key))
                    doc[key] = ToBsonValue(entry.Value);
            }

            return doc;
        }

        if (value is IEnumerable enumerable)
        {
            var array = new BsonArray();
            foreach (var item in enumerable)
                array.Add(ToBsonValue(item));

            return array;
        }

        return BsonValue.Create(value);
    }

    /// <summary>Converts a string-keyed dictionary into a <see cref="BsonDocument"/>.</summary>
    public static BsonDocument ToBsonDocument(IDictionary<string, object?> dictionary)
    {
        var doc = new BsonDocument();
        foreach (var (key, val) in dictionary)
            doc[key] = ToBsonValue(val);

        return doc;
    }
}
