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
namespace Tests.Rms.Risk.Mango.Language;

[TestFixture]
internal class LetCollectionSerializationTests
{
    [Test]
    public void NamedArrayAddsNamedValuesToObject()
    {
        var array = new AstLetArray("values", [
            new AstLetExpression(new AstExpressionNumber(1), "first"),
            new AstLetExpression(new AstExpressionString("two"), "second")
        ], true);
        var target = new JsonObject();

        array.AddToJson(target);

        Assert.That(target.ToJsonString(), Is.EqualTo("{\"values\":[{\"first\":1},{\"second\":\"two\"}]}"));
    }

    [Test]
    public void UnnamedObjectAddsObjectToArray()
    {
        var value = new AstLetArray(null, [
            new AstLetExpression(new AstExpressionNumber(1), "count")
        ], false);
        var target = new JsonArray();

        value.AddToJson(target);

        Assert.That(target.ToJsonString(), Is.EqualTo("[{\"count\":1}]"));
    }

    [Test]
    public void NamedArrayRequiresNameWhenAddedToObject()
    {
        var array = new AstLetArray(null, [], true);

        Assert.That(() => array.AddToJson(new JsonObject()), Throws.Exception.With.Message.EqualTo("Array name must be specified"));
    }
}
