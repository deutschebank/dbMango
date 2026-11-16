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
using Rms.Risk.Mango.Pivot.UI.Services;

namespace Tests.Rms.Risk.Mango.PivotUI;

[TestFixture]
internal class JsonUtilsTests
{
    private sealed class Value { public string Name { get; set; } = string.Empty; }

    [TestCase("{\"name\":\"value\"}", true)]
    [TestCase("[1,2]", true)]
    [TestCase("not json", false)]
    [TestCase("", false)]
    public void IsValidJson_RecognizesObjectAndArrayDocuments(string json, bool expected)
    {
        Assert.That(JsonUtils.IsValidJson(json), Is.EqualTo(expected));
    }

    [Test]
    public void ToJsonAndFromJson_RoundTripObject()
    {
        var json = JsonUtils.ToJson(new Value { Name = "dbMango" });
        var value = JsonUtils.FromJson<Value>(json);

        Assert.That(value!.Name, Is.EqualTo("dbMango"));
    }

    [Test]
    public void FromJson_RejectsHtmlResponse()
    {
        Assert.That(() => JsonUtils.FromJson<Value>("<!doctype html><html/>"), Throws.TypeOf<ApplicationException>());
    }
}
