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
internal class PrimitiveExpressionFormattingTests
{
    [Test]
    public void NullExpressionFormatsAsARecognizedAfhLiteral()
    {
        var expression = new AstExpressionNull();
        var ast = LanguageParser.ParseScriptToAST(
            $$"""FROM "collection" PIPELINE { WHERE value != {{expression.AsText()}} }""");

        Assert.Multiple(() =>
        {
            Assert.That(expression.AsText(), Is.EqualTo("null"));
            Assert.That(ast.Pipeline!.AsJson()!.ToJsonString(),
                Is.EqualTo("""[{"$match":{"value":{"$ne":null}}}]"""));
        });
    }

    [TestCase("42", true, "42")]
    [TestCase("1.5", false, "1.5")]
    public void NumberStringConstructorDistinguishesIntegralAndDecimalValues(string value, bool isLong, string expectedJson)
    {
        var expression = new AstExpressionNumber(value);

        Assert.Multiple(() =>
        {
            Assert.That(expression.IsLong, Is.EqualTo(isLong));
            Assert.That(expression.AsJson()!.ToJsonString(), Is.EqualTo(expectedJson));
        });
    }

    [Test]
    public void PrimitiveExpressionsSerializeTheirNativeValues()
    {
        Assert.Multiple(() =>
        {
            Assert.That(new AstExpressionBool(false).AsJson()!.ToJsonString(), Is.EqualTo("false"));
            Assert.That(new AstExpressionNull().AsJson(), Is.Null);
            Assert.That(new AstExpressionString("text").AsJson()!.ToJsonString(), Is.EqualTo("\"text\""));
            Assert.That(new AstExpressionVariable("$field").AsJson()!.ToJsonString(), Is.EqualTo("\"$field\""));
        });
    }

    [Test]
    public void NamedFunctionArgumentsUseMultilineScriptFormat()
    {
        var function = new AstExpressionFunctionCall("dateFromParts", [
            new AstFunctionArgument("year", new AstExpressionNumber(2025)),
            new AstFunctionArgument("month", new AstExpressionNumber(6))
        ]);

        Assert.That(function.AsText(), Does.Contain("year: 2025").And.Contain("month: 6"));
    }
}
