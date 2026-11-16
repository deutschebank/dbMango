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
using Rms.Risk.Mango.Language.Parsers;

namespace Tests.Rms.Risk.Mango.Language;

[TestFixture]
internal class ParserDiagnosticsAndRawJsonTests
{
    [Test]
    public void InvalidScriptReportsParserSyntaxError()
    {
        var exception = Assert.Throws<SyntaxErrorException>(
            () => LanguageParser.ParseScriptToAST("FROM \"collection\" PIPELINE { WHERE }"));

        Assert.Multiple(() =>
        {
            Assert.That(exception!.Component, Is.EqualTo("parser"));
            Assert.That(exception.Line, Is.GreaterThan(0));
            Assert.That(exception.Position, Is.GreaterThanOrEqualTo(0));
        });
    }

    [Test]
    public void InvalidJsonReportsParserSyntaxError()
    {
        var exception = Assert.Throws<SyntaxErrorException>(() => LanguageParser.ParseJsonForFun("{ \"value\": }"));

        Assert.That(exception!.Component, Is.EqualTo("parser"));
    }

    [Test]
    public void RawDoJsonPreservesNestedValuesAndNull()
    {
        var ast = LanguageParser.ParseScriptToAST("""
            FROM "collection"
            PIPELINE {
                DO { variable: value, nested: { enabled: true, ratio: 1.5 }, items: [1, null, "three"] }
            }
            """);
        var stage = ast.Pipeline!.Children.OfType<AstStageDo>().Single();

        Assert.That(stage.Json!.ToJsonString(), Is.EqualTo("{\"variable\":\"value\",\"nested\":{\"enabled\":true,\"ratio\":1.5},\"items\":[1,null,\"three\"]}"));
    }
}
