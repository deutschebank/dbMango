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

/// <summary>A node in a resolved schema form tree.</summary>
public sealed class SchemaFormSchemaNode
{
    /// <summary>Property name, or the root or array-item marker.</summary>
    public string Name { get; init; } = string.Empty;
    /// <summary>Path identifying this node in the document.</summary>
    public string Path { get; init; } = "$";
    /// <summary>Resolved BSON schema for the node.</summary>
    public BsonDocument Schema { get; init; } = [];
    /// <summary>Allowed type names inferred from the schema.</summary>
    public HashSet<string> Types { get; init; } = [];
    /// <summary>Whether the parent requires this property.</summary>
    public bool IsRequired { get; init; }
    /// <summary>Child nodes keyed by object property name.</summary>
    public Dictionary<string, SchemaFormSchemaNode> Properties { get; init; } = new(StringComparer.Ordinal);
    /// <summary>Schema node for array elements, when specified.</summary>
    public SchemaFormSchemaNode? Items { get; init; }

    /// <summary>Whether the node permits an array.</summary>
    public bool IsArray => Types.Contains("array");
    /// <summary>Whether the node permits an object.</summary>
    public bool IsObject => Types.Contains("object");
    /// <summary>Whether the node permits an array or an object.</summary>
    public bool IsComplex => IsArray || IsObject;
}
