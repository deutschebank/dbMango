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
internal class FunctionCallSerializationTests
{
    [Test]
    public void SingleUnnamedArgumentSerializesWithoutArray()
    {
        var function = new AstExpressionFunctionCall("abs", [new AstFunctionArgument(null, new AstExpressionNumber(-5))]);

        Assert.That(function.AsJson()!.ToJsonString(), Is.EqualTo("{\"$abs\":-5}"));
    }

    [Test]
    public void MultipleUnnamedArgumentsSerializeAsArray()
    {
        var function = new AstExpressionFunctionCall("concat", [
            new AstFunctionArgument(null, new AstExpressionString("first")),
            new AstFunctionArgument(null, new AstExpressionString("second"))
        ]);

        Assert.That(function.AsJson()!.ToJsonString(), Is.EqualTo("{\"$concat\":[\"first\",\"second\"]}"));
    }

    [Test]
    public void NamedArgumentsSerializeAsObject()
    {
        var function = new AstExpressionFunctionCall("dateFromParts", [
            new AstFunctionArgument("year", new AstExpressionNumber(2025)),
            new AstFunctionArgument("month", new AstExpressionNumber(6))
        ]);

        Assert.That(function.AsJson()!.ToJsonString(), Is.EqualTo("{\"$dateFromParts\":{\"year\":2025,\"month\":6}}"));
    }
}
