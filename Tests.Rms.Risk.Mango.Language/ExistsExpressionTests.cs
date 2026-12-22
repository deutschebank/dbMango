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
internal class ExistsExpressionTests
{
    [TestCase(true, "{\"$exists\":true}")]
    [TestCase(false, "{\"$exists\":false}")]
    public void ExistsExpressionSerializesRequestedExistence(bool exists, string expected)
    {
        var expression = new AstExpressionExists("details.value", exists);

        Assert.Multiple(() =>
        {
            Assert.That(expression.Name, Is.EqualTo("details.value"));
            Assert.That(expression.Exists, Is.EqualTo(exists));
            Assert.That(expression.AsJson()!.ToJsonString(), Is.EqualTo(expected));
        });
    }
}
