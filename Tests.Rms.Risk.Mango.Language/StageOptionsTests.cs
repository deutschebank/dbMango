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
internal class StageOptionsTests
{
    [Test]
    public void OptionsAreParsedAndAppliedToStageJson()
    {
        var ast = LanguageParser.ParseScriptToAST("""
            FROM "collection"
            PIPELINE {
                SORT BY score DESC OPTIONS { "score": 1, "limit": 10 }
            }
            """);

        var stage = ast.Pipeline!.Children.OfType<AstStageSortBy>().Single();

        Assert.Multiple(() =>
        {
            Assert.That(stage.Options, Is.Not.Null);
            Assert.That(stage.Options!["limit"]!.GetValue<int>(), Is.EqualTo(10));
            Assert.That(stage.AsJson()!.ToJsonString(), Is.EqualTo("{\"$sort\":{\"score\":1,\"limit\":10}}"));
        });
    }
}
