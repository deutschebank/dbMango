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

namespace Rms.Risk.Mango.Pivot.Core.MongoDb;

internal static class BsonReadHelper
{
    public static string GetString(this BsonDocument doc, string name, string defaultValue = "") =>
        doc.TryGetValue(name, out var val) && !val.IsBsonNull
            ? (val.IsString ? val.AsString : val.ToString() ?? defaultValue)
            : defaultValue;

    public static int GetInt32(this BsonDocument doc, string name, int defaultValue = 0) =>
        doc.TryGetValue(name, out var val) && !val.IsBsonNull
            ? val.ToInt32()
            : defaultValue;

    public static int? GetNullableInt32(this BsonDocument doc, string name) =>
        doc.TryGetValue(name, out var val) && !val.IsBsonNull
            ? val.ToInt32()
            : null;

    public static long GetInt64(this BsonDocument doc, string name, long defaultValue = 0L) =>
        doc.TryGetValue(name, out var val) && !val.IsBsonNull
            ? val.ToInt64()
            : defaultValue;

    public static double GetDouble(this BsonDocument doc, string name, double defaultValue = 0.0) =>
        doc.TryGetValue(name, out var val) && !val.IsBsonNull
            ? val.ToDouble()
            : defaultValue;

    public static bool GetBoolean(this BsonDocument doc, string name, bool defaultValue = false) =>
        doc.TryGetValue(name, out var val) && !val.IsBsonNull
            ? val.ToBoolean()
            : defaultValue;

    public static BsonDocument? GetDocument(this BsonDocument doc, string name) =>
        doc.TryGetValue(name, out var val) && val.IsBsonDocument
            ? val.AsBsonDocument
            : null;
}
