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
internal class JoinAndUnwindStageTests
{
    [Test]
    public void JoinWithLetAndNestedPipelineSerializesLookupDetails()
    {
        var ast = LanguageParser.ParseScriptToAST("""
            FROM "orders"
            PIPELINE {
                JOIN "customers" AS customer ON customerId == id LET customerId AS orderCustomerId PIPELINE { WHERE active == true }
            }
            """);

        var stage = ast.Pipeline!.Children.OfType<AstStageJoin>().Single();
        var json = stage.AsJson()!.ToJsonString();

        Assert.Multiple(() =>
        {
            Assert.That(stage.Collection, Is.EqualTo("customers"));
            Assert.That(stage.AsField, Is.EqualTo("customer"));
            Assert.That(stage.Pipeline, Is.Not.Null);
            Assert.That(json, Does.Contain("$lookup").And.Contain("localField").And.Contain("foreignField").And.Contain("orderCustomerId").And.Contain("pipeline"));
        });
    }

    [Test]
    public void UnwindWithIndexSerializesArrayIndex()
    {
        var ast = LanguageParser.ParseScriptToAST("""
            FROM "orders"
            PIPELINE {
                UNWIND items INDEX itemIndex
            }
            """);

        var stage = ast.Pipeline!.Children.OfType<AstStageUnwind>().Single();

        Assert.That(stage.AsJson()!.ToJsonString(), Is.EqualTo("{\"$unwind\":{\"path\":\"$items\",\"includeArrayIndex\":\"itemIndex\"}}"));
    }
}
