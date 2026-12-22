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
using MongoDB.Bson.Serialization.Attributes;

namespace Rms.Risk.Mango.Pivot.Core.Models;

/// <summary>Encoded identifier, purpose and value type of a mapped field.</summary>
[BsonIgnoreExtraElements]
public class SingleFieldMapping : ICloneable
{
    /// <inheritdoc />
    public override string ToString() => $"{Id} {Type} {Purpose}";

    /// <summary>Gets or sets the encoded field identifier.</summary>
    public int               Id      { get; set; }
    /// <summary>Gets or sets the field's pivot purpose.</summary>
    public PivotFieldPurpose Purpose { get; set; }

    /// <summary>Gets or sets the runtime field type.</summary>
    [BsonIgnore]
    public Type Type { get; set; } = typeof(object);

    /// <summary>Gets or sets the fully qualified type name, falling back to object if unresolved.</summary>
    public string TypeName
    {
        get => Type.FullName!;
        set => Type = Type.GetType( value ) ?? typeof(object);
    }


    object ICloneable.        Clone() => Clone();
    /// <summary>Creates a copy of the mapping.</summary>
    public SingleFieldMapping Clone() => (SingleFieldMapping)MemberwiseClone();
}