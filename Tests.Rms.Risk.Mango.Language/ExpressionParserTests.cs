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
internal class ExpressionParserTests
{
    [TestCase("amount >= 100 AND status != \"closed\"", "{\"$and\":[{\"amount\":{\"$gte\":100}},{\"status\":{\"$ne\":\"closed\"}}]}" )]
    [TestCase("score + 5 * 2 > 20", "{\"$gt\":[{\"$add\":[\"$score\",{\"$multiply\":[5,2]}]},20]}" )]
    public void WhereExpressionPreservesOperatorPrecedence(string expression, string expected)
    {
        var script = $"FROM \"collection\"\nPIPELINE {{\n    WHERE {expression}\n}}";
        var ast = LanguageParser.ParseScriptToAST(script);

        var stage = ast.Pipeline!.Children.OfType<AstStageWhere>().Single();

        Assert.That(stage.AsJson()!.ToJsonString(), Is.EqualTo($"{{\"$match\":{expected}}}"));
    }

    [Test]
    public void WhereExpressionParsesInExistsAndProjectionForms()
    {
        var ast = LanguageParser.ParseScriptToAST("""
            FROM "collection"
            PIPELINE {
                WHERE category IN ("A", "B") AND details EXISTS AND details IS { "active": true }
            }
            """);

        var stage = ast.Pipeline!.Children.OfType<AstStageWhere>().Single();

        Assert.That(stage.AsJson()!.ToJsonString(), Does.Contain("$in").And.Contain("$exists").And.Contain("active"));
    }
}
