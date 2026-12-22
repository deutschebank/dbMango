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
namespace Tests.Rms.Risk.Mango.Services;

[TestFixture]
internal class BsonJsonHelperTests
{
    [Test]
    public void ToIndentedJson_Document_ReturnsEmptyForNullAndFormattedForNonNull()
    {
        Assert.AreEqual("", BsonJsonHelper.ToIndentedJson((BsonDocument?)null));

        var doc  = new BsonDocument { ["name"] = "trades", ["count"] = 42 };
        var json = BsonJsonHelper.ToIndentedJson(doc);

        Assert.IsTrue(json.Contains("\"name\" : \"trades\""));
        Assert.IsTrue(json.Contains("\"count\" : 42"));
        Assert.IsTrue(json.Contains('\n'));
    }

    [Test]
    public void ToIndentedJson_Documents_ReturnsEmptyForNullAndArrayForNonNull()
    {
        Assert.AreEqual("", BsonJsonHelper.ToIndentedJson((IEnumerable<BsonDocument>?)null));

        var docs = new[] { new BsonDocument("a", 1), new BsonDocument("b", 2) };
        var json = BsonJsonHelper.ToIndentedJson(docs);

        Assert.IsTrue(json.StartsWith("["));
        Assert.IsTrue(json.Contains("\"a\" : 1"));
        Assert.IsTrue(json.Contains("\"b\" : 2"));
    }

    [Test]
    public void TryParseDocument_HandlesNullEmptyInvalidAndValid()
    {
        Assert.IsFalse(BsonJsonHelper.TryParseDocument(null, out var d1));
        Assert.IsNull(d1);

        Assert.IsFalse(BsonJsonHelper.TryParseDocument("   ", out var d2));
        Assert.IsNull(d2);

        Assert.IsFalse(BsonJsonHelper.TryParseDocument("{ invalid", out var d3));
        Assert.IsNull(d3);

        Assert.IsTrue(BsonJsonHelper.TryParseDocument("{ \"ok\": 1 }", out var d4));
        Assert.IsNotNull(d4);
        Assert.AreEqual(1, d4!["ok"].AsInt32);
    }

    [Test]
    public void ParseDocumentArray_HandlesEmptyAndValidArray()
    {
        var empty = BsonJsonHelper.ParseDocumentArray("   ");
        Assert.AreEqual(0, empty.Count);

        var array = BsonJsonHelper.ParseDocumentArray("[{ \"$match\": { \"x\": 1 } }, { \"$limit\": 5 }]");
        Assert.AreEqual(2, array.Count);
        Assert.AreEqual(5, array[1].AsBsonDocument["$limit"].AsInt32);
    }

    [Test]
    public void ParseDocuments_ParsesSingleObjectOrArrayAndRejectsNonObjects()
    {
        Assert.AreEqual(0, BsonJsonHelper.ParseDocuments("").Count);

        var single = BsonJsonHelper.ParseDocuments("{ \"id\": 1 }");
        Assert.AreEqual(1, single.Count);
        Assert.AreEqual(1, single[0]["id"].AsInt32);

        var many = BsonJsonHelper.ParseDocuments("  [ { \"id\": 1 }, { \"id\": 2 } ]");
        Assert.AreEqual(2, many.Count);
        Assert.AreEqual(2, many[1]["id"].AsInt32);

        Assert.Throws<FormatException>(() => BsonJsonHelper.ParseDocuments("[1, 2, 3]"));
    }

    [Test]
    public void ToBsonValue_ConvertsPrimitivesDictionariesAndEnumerables()
    {
        Assert.AreEqual(BsonNull.Value, BsonJsonHelper.ToBsonValue(null));
        Assert.AreEqual(new BsonString("abc"), BsonJsonHelper.ToBsonValue("abc"));

        var existing = new BsonInt64(99L);
        Assert.AreSame(existing, BsonJsonHelper.ToBsonValue(existing));

        var nested = new Dictionary<string, object?>
        {
            ["name"]  = "desk",
            ["items"] = new object?[] { 1, "two", null }
        };

        var bson = BsonJsonHelper.ToBsonValue(nested).AsBsonDocument;
        Assert.AreEqual("desk", bson["name"].AsString);
        Assert.AreEqual(3, bson["items"].AsBsonArray.Count);
        Assert.AreEqual(1, bson["items"].AsBsonArray[0].AsInt32);
        Assert.AreEqual("two", bson["items"].AsBsonArray[1].AsString);
        Assert.AreEqual(BsonNull.Value, bson["items"].AsBsonArray[2]);
    }
}
