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
internal class GroupByStageTests
{
    [Test]
    public void SingleUnnamedIdSerializesAsScalarGroupKey()
    {
        var stage = new AstStageGroupBy(
            [new AstLetExpression(new AstExpressionVariable("category"))],
            [new AstLetExpression(new AstExpressionFunctionCall("sum", [new AstFunctionArgument(null, new AstExpressionVariable("amount"))]), "total")]);

        Assert.That(stage.AsJson()!.ToJsonString(), Is.EqualTo("{\"$group\":{\"_id\":\"$category\",\"total\":{\"$sum\":\"$amount\"}}}"));
    }

    [Test]
    public void NamedIdFieldsSerializeAsGroupKeyObject()
    {
        var stage = new AstStageGroupBy(
            [
                new AstLetExpression(new AstExpressionVariable("country"), "country"),
                new AstLetExpression(new AstExpressionVariable("desk"), "desk")
            ],
            []);

        Assert.That(stage.AsJson()!.ToJsonString(), Is.EqualTo("{\"$group\":{\"_id\":{\"country\":\"$country\",\"desk\":\"$desk\"}}}"));
    }
}
