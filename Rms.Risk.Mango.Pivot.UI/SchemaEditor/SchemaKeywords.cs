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

namespace Rms.Risk.Mango.Pivot.UI.SchemaEditor;

/// <summary>Defines the native MongoDB schema palette and the structure of its keyword values.</summary>
public static class SchemaKeywords
{
    /// <summary>All BSON schema type aliases, including legacy types and the numeric family alias.</summary>
    public static IReadOnlyList<string> BsonTypes { get; } =
    [
        "object", "array", "string", "bool", "null", "double", "int", "long", "decimal",
        "objectId", "date", "timestamp", "binData", "regex", "javascript", "javascriptWithScope",
        "symbol", "dbPointer", "undefined", "minKey", "maxKey", "number"
    ];

    /// <summary>JSON types accepted by MongoDB's schema dialect.</summary>
    public static IReadOnlyList<string> JsonTypes { get; } = ["object", "array", "string", "boolean", "null", "number"];

    /// <summary>Native keyword names, grouped by the kind of value the visual inspector edits.</summary>
    public static IReadOnlyDictionary<string, string> Roles { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["bsonType"] = "BsonTypes", ["type"] = "JsonTypes",
        ["title"] = "Text", ["description"] = "Text",
        ["properties"] = "SchemaMap", ["required"] = "Strings",
        ["patternProperties"] = "SchemaMap", ["additionalProperties"] = "SchemaOrBoolean",
        ["minProperties"] = "Count", ["maxProperties"] = "Count",
        ["dependencies"] = "Dependencies", ["items"] = "SchemaOrTuple", ["additionalItems"] = "SchemaOrBoolean",
        ["minItems"] = "Count", ["maxItems"] = "Count", ["uniqueItems"] = "Boolean",
        ["minLength"] = "Count", ["maxLength"] = "Count", ["pattern"] = "Text",
        ["minimum"] = "Number", ["maximum"] = "Number", ["multipleOf"] = "Number",
        ["exclusiveMinimum"] = "Boolean", ["exclusiveMaximum"] = "Boolean",
        ["enum"] = "Values", ["allOf"] = "Schemas", ["anyOf"] = "Schemas", ["oneOf"] = "Schemas", ["not"] = "Schema"
    };

    /// <summary>Finds the editor role of a field without discarding imported extension keywords.</summary>
    public static string FieldRole(string parentRole, string name) => parentRole switch
    {
        "Schema" => Roles.GetValueOrDefault(name, name is "$defs" or "definitions" ? "SchemaMap" : "Value"),
        "SchemaMap" => "Schema",
        "Dependencies" => "Dependency",
        _ => "Value"
    };

    /// <summary>Creates a new, editable value for a palette entry.</summary>
    public static BsonValue Create(string role) => role switch
    {
        "BsonTypes" => new BsonString("object"),
        "JsonTypes" => new BsonString("object"),
        "Schema" or "SchemaMap" or "SchemaOrBoolean" or "SchemaOrTuple" or "Dependencies" => new BsonDocument(),
        "Schemas" => new BsonArray { new BsonDocument() },
        "Values" or "Strings" or "Dependency" => new BsonArray(),
        "Boolean" => BsonBoolean.False,
        "Count" => new BsonInt32(0),
        "Number" => new BsonDecimal128(Decimal128.Zero),
        _ => new BsonString("")
    };

    /// <summary>Returns schema-level compatibility errors; MongoDB remains authoritative for validation semantics.</summary>
    public static IReadOnlyList<string> CheckNative(BsonDocument schema)
    {
        var errors = new List<string>();
        Visit(schema, "$");
        return errors;

        void Visit(BsonDocument node, string path)
        {
            foreach (var element in node)
            {
                var location = $"{path}/{SchemaEditorSession.Escape(element.Name)}";
                if (!Roles.TryGetValue(element.Name, out var role))
                {
                    errors.Add($"{location}: not a native MongoDB schema keyword. Preserve it in the draft or explicitly convert/remove it.");
                    continue;
                }

                var value = element.Value;
                var valid = role switch
                {
                    "BsonTypes" or "JsonTypes" => IsTypeList(value, role == "BsonTypes" ? BsonTypes : JsonTypes),
                    "Text" => value.IsString,
                    "Boolean" => value.IsBoolean,
                    "Count" => (value.IsInt32 || value.IsInt64) && value.ToInt64() >= 0,
                    "Number" => value.IsNumeric,
                    "Schema" or "SchemaMap" or "Dependencies" => value.IsBsonDocument,
                    "SchemaOrBoolean" => value.IsBoolean || value.IsBsonDocument,
                    "SchemaOrTuple" => value.IsBsonDocument || value is BsonArray tuple && tuple.All(x => x.IsBsonDocument),
                    "Schemas" => value is BsonArray schemas && schemas.Count > 0 && schemas.All(x => x.IsBsonDocument),
                    "Strings" => value is BsonArray names && names.Count > 0 && names.All(x => x.IsString) && names.Distinct().Count() == names.Count,
                    "Values" => value is BsonArray values && values.Count > 0,
                    _ => false
                };
                if (!valid)
                {
                    errors.Add($"{location}: invalid {role} value.");
                    continue;
                }
                if (role == "SchemaMap")
                {
                    foreach (var child in value.AsBsonDocument)
                        if (child.Value is BsonDocument childSchema) Visit(childSchema, $"{location}/{SchemaEditorSession.Escape(child.Name)}");
                        else errors.Add($"{location}: each property needs a schema object.");
                }
                else if (role == "Dependencies")
                {
                    foreach (var dependency in value.AsBsonDocument)
                        if (dependency.Value is BsonDocument dependencySchema) Visit(dependencySchema, location);
                        else if (dependency.Value is not BsonArray fields || fields.Count == 0 || !fields.All(x => x.IsString) || fields.Distinct().Count() != fields.Count)
                            errors.Add($"{location}: dependencies need a nonempty unique field list or a schema.");
                }
                else if (role is "Schema" or "SchemaOrBoolean" or "SchemaOrTuple" && value is BsonDocument child)
                    Visit(child, location);
                else if (role is "Schemas" or "SchemaOrTuple" && value is BsonArray array)
                    for (var i = 0; i < array.Count; i++) Visit(array[i].AsBsonDocument, $"{location}/{i}");
            }
        }
    }

    private static bool IsTypeList(BsonValue value, IReadOnlyList<string> allowed)
    {
        if (value.IsString) return allowed.Contains(value.AsString);
        return value is BsonArray array && array.Count > 0 && array.All(x => x.IsString && allowed.Contains(x.AsString))
               && array.Distinct().Count() == array.Count;
    }
}
