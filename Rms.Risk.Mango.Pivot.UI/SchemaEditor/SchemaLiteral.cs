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
using System.Globalization;
using System.Text.Json;
using MongoDB.Bson;

namespace Rms.Risk.Mango.Pivot.UI.SchemaEditor;

/// <summary>Structured BSON literal editing without evaluating JavaScript or rounding exact numbers.</summary>
public static class SchemaLiteral
{
    /// <summary>Literal representations available in value editors, independently of schema type aliases.</summary>
    public static IReadOnlyList<string> Kinds { get; } =
    [
        "Object", "Array", "String", "Boolean", "Int32", "Int64", "Double", "Decimal128", "DateTime",
        "ObjectId", "Timestamp", "Binary", "RegularExpression", "JavaScript", "JavaScriptWithScope",
        "Symbol", "Null", "Undefined", "MinKey", "MaxKey"
    ];

    /// <summary>Creates an explicitly selected representation.</summary>
    public static BsonValue Create(string kind) => kind switch
    {
        "Object" => new BsonDocument(), "Array" => new BsonArray(), "String" => new BsonString(""),
        "Boolean" => BsonBoolean.False, "Int32" => new BsonInt32(0), "Int64" => new BsonInt64(0),
        "Double" => new BsonDouble(0), "Decimal128" => new BsonDecimal128(Decimal128.Zero),
        "DateTime" => new BsonDateTime(0), "ObjectId" => new BsonObjectId(ObjectId.Empty),
        "Timestamp" => new BsonTimestamp(0), "Binary" => new BsonBinaryData([], BsonBinarySubType.Binary),
        "RegularExpression" => new BsonRegularExpression(""), "JavaScript" => new BsonJavaScript(""),
        "JavaScriptWithScope" => new BsonJavaScriptWithScope("", new BsonDocument()),
        "Symbol" => BsonSymbol.Create(""), "Null" => BsonNull.Value, "Undefined" => BsonUndefined.Value,
        "MinKey" => BsonMinKey.Value, "MaxKey" => BsonMaxKey.Value,
        _ => throw new FormatException($"Unsupported literal representation '{kind}'.")
    };

    /// <summary>Parses an ordinary scalar in its existing representation.</summary>
    public static BsonValue ParseScalar(BsonValue previous, string text) => previous.BsonType switch
    {
        BsonType.String => new BsonString(text),
        BsonType.Boolean => new BsonBoolean(bool.Parse(text)),
        BsonType.Int32 => new BsonInt32(int.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture)),
        BsonType.Int64 => new BsonInt64(long.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture)),
        BsonType.Double => new BsonDouble(double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture)),
        BsonType.Decimal128 => new BsonDecimal128(Decimal128.Parse(text)),
        _ => throw new FormatException("Use the structured BSON literal editor for this value.")
    };

    /// <summary>Formats scalar input with invariant culture.</summary>
    public static string ScalarText(BsonValue value) => value.BsonType switch
    {
        BsonType.String => value.AsString,
        BsonType.Boolean => value.AsBoolean ? "true" : "false",
        BsonType.Double => value.AsDouble.ToString("R", CultureInfo.InvariantCulture),
        _ => value.ToString() ?? ""
    };

    /// <summary>Whether a value has editable Extended JSON wrapper fields.</summary>
    public static bool HasParts(BsonValue value) => value.BsonType is BsonType.DateTime or BsonType.ObjectId
        or BsonType.Timestamp or BsonType.Binary or BsonType.RegularExpression or BsonType.JavaScript
        or BsonType.JavaScriptWithScope or BsonType.Symbol;

    /// <summary>Exposes canonical literal wrappers as ordinary GUI-editable objects.</summary>
    public static BsonDocument Parts(BsonValue value)
    {
        using var json = JsonDocument.Parse(SchemaEditorSession.Format(new BsonDocument("value", value)));
        return Plain(json.RootElement.GetProperty("value")).AsBsonDocument;
    }

    /// <summary>Converts edited wrapper fields back to a BSON literal, rejecting representation changes.</summary>
    public static BsonValue FromParts(BsonValue previous, BsonDocument parts)
    {
        var parsed = BsonDocument.Parse(new BsonDocument("value", parts).ToJson())["value"];
        if (parsed.BsonType != previous.BsonType) throw new FormatException("Literal wrapper fields must retain the selected BSON representation.");
        return parsed;
    }

    private static BsonValue Plain(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Object => new BsonDocument(value.EnumerateObject().Select(x => new BsonElement(x.Name, Plain(x.Value)))),
        JsonValueKind.Array => new BsonArray(value.EnumerateArray().Select(Plain)),
        JsonValueKind.String => new BsonString(value.GetString()!),
        JsonValueKind.Number => value.TryGetInt64(out var number) ? new BsonInt64(number) : new BsonDouble(value.GetDouble()),
        JsonValueKind.True => BsonBoolean.True, JsonValueKind.False => BsonBoolean.False,
        JsonValueKind.Null => BsonNull.Value,
        _ => throw new FormatException("Unsupported Extended JSON literal.")
    };
}
