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
public class ReplaceStageTests
{
    [Test]
    public void ReplaceWithIdSerializesIdAndReplacementFields()
    {
        var ast = LanguageParser.ParseScriptToAST("""
            FROM "collection"
            PIPELINE {
                REPLACE ID { accountId } name AS displayName, score + 1 AS nextScore
            }
            """);

        var stage = ast.Pipeline!.Children.OfType<AstStageReplace>().Single();

        Assert.Multiple(() =>
        {
            Assert.That(stage.IdFields, Has.Count.EqualTo(1));
            Assert.That(stage.Fields, Has.Count.EqualTo(2));
            Assert.That(stage.AsJson()!.ToJsonString(), Is.EqualTo("{\"$replaceWith\":{\"_id\":{\"accountId\":\"$accountId\"},\"displayName\":\"$name\",\"nextScore\":{\"$add\":[\"$score\",1]}}}"));
        });
    }
}
