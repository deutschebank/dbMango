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
public class ProjectionExpressionTests
{
    [Test]
    public void ProjectionExpressionAssociatesFieldWithJsonProjection()
    {
        var projection = new JsonObject
        {
            ["active"] = true,
            ["tier"] = 2
        };
        var expression = new AstExpressionProjection("details", projection);

        Assert.Multiple(() =>
        {
            Assert.That(expression.Name, Is.EqualTo("details"));
            Assert.That(expression.Projection, Is.SameAs(projection));
            Assert.That(expression.AsJson()!.ToJsonString(), Is.EqualTo("{\"details\":{\"active\":true,\"tier\":2}}"));
        });
    }
}
