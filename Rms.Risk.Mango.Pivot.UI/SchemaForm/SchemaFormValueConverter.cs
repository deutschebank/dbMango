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

namespace Rms.Risk.Mango.Pivot.UI.SchemaForm;

/// <summary>Converts between schema-form input text and BSON scalar values.</summary>
public static class SchemaFormValueConverter
{
    /// <summary>Determines whether an input should be interpreted as a BSON ObjectId.</summary>
    public static bool IsObjectIdSchema(BsonDocument schema, string fieldName, BsonValue? currentValue)
    {
        if (currentValue is BsonObjectId)
        {
            return true;
        }

        if (schema.TryGetValue("bsonType", out var bsonType) && bsonType.IsString && string.Equals(bsonType.AsString, "objectId", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (fieldName == "_id" && schema.TryGetValue("type", out var typeValue) && typeValue.IsString && typeValue.AsString == "string")
        {
            return true;
        }

        return false;
    }

    /// <summary>Parses input according to the schema, preserving the current value on invalid typed input.</summary>
    /// <returns>The parsed value, null for blank input, or the current value when parsing fails.</returns>
    public static BsonValue? ParseScalarValue(BsonDocument schema, string fieldName, string? value, BsonValue? currentValue)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalized = value.Trim();

        if (IsObjectIdSchema(schema, fieldName, currentValue))
        {
            if (ObjectId.TryParse(normalized, out var objectId))
            {
                return objectId;
            }

            return currentValue;
        }

        var types = SchemaFormSchemaParser.GetTypes(schema);

        if (types.Contains("boolean"))
        {
            if (bool.TryParse(normalized, out var b))
            {
                return b;
            }

            return currentValue;
        }

        if (types.Contains("integer"))
        {
            if (long.TryParse(normalized, out var n))
            {
                return n;
            }

            return currentValue;
        }

        if (types.Contains("number"))
        {
            if (double.TryParse(normalized, out var n))
            {
                return n;
            }

            return currentValue;
        }

        if (types.Contains("null") && string.Equals(normalized, "null", StringComparison.OrdinalIgnoreCase))
        {
            return BsonNull.Value;
        }

        return normalized;
    }

    /// <summary>Formats a BSON value for display in a form field.</summary>
    public static string ToDisplayString(BsonValue? value)
    {
        if (value is null || value.IsBsonNull)
        {
            return string.Empty;
        }

        return value.BsonType switch
        {
            BsonType.String => value.AsString,
            BsonType.ObjectId => value.AsObjectId.ToString(),
            BsonType.Boolean => value.AsBoolean ? "true" : "false",
            BsonType.DateTime => value.ToUniversalTime().ToString("O"),
            _ => value.ToString() ?? string.Empty
        };
    }
}
