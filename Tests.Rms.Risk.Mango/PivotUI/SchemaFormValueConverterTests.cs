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
using Rms.Risk.Mango.Pivot.UI.SchemaForm;

namespace Tests.Rms.Risk.Mango.PivotUI;

[TestFixture]
public class SchemaFormValueConverterTests
{
    [Test]
    public void ParseScalarValue_ConvertsSupportedScalarTypes()
    {
        Assert.That(SchemaFormValueConverter.ParseScalarValue(new BsonDocument("type", "boolean"), "flag", "true", null)!.AsBoolean, Is.True);
        Assert.That(SchemaFormValueConverter.ParseScalarValue(new BsonDocument("type", "integer"), "count", "42", null)!.AsInt64, Is.EqualTo(42));
        Assert.That(SchemaFormValueConverter.ParseScalarValue(new BsonDocument("type", "number"), "ratio", "1.5", null)!.AsDouble, Is.EqualTo(1.5));
    }

    [Test]
    public void ParseScalarValue_RetainsCurrentValueWhenConversionFails()
    {
        var current = new BsonInt32(7);

        Assert.That(SchemaFormValueConverter.ParseScalarValue(new BsonDocument("type", "integer"), "count", "invalid", current), Is.SameAs(current));
    }

    [Test]
    public void ObjectIdSchema_DetectsIdFieldsAndParsesValidValues()
    {
        var id = ObjectId.GenerateNewId();
        var result = SchemaFormValueConverter.ParseScalarValue(new BsonDocument("type", "string"), "_id", id.ToString(), null);

        Assert.That(result!.AsObjectId, Is.EqualTo(id));
        Assert.That(SchemaFormValueConverter.ToDisplayString(result), Is.EqualTo(id.ToString()));
    }
}
