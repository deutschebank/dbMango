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
internal class SpecializedStageEdgeCaseTests
{
    [Test]
    public void UnwindWithoutIndexUsesPathOnlyForm()
    {
        var ast = LanguageParser.ParseScriptToAST("""
            FROM "collection"
            PIPELINE { UNWIND items }
            """);
        var stage = ast.Pipeline!.Children.OfType<AstStageUnwind>().Single();

        Assert.Multiple(() =>
        {
            Assert.That(stage.Index, Is.Empty);
            Assert.That(stage.AsJson()!.ToJsonString(), Is.EqualTo("{\"$unwind\":{\"path\":\"$items\"}}"));
        });
    }

    [Test]
    public void JoinSupportsStringAlias()
    {
        var ast = LanguageParser.ParseScriptToAST("""
            FROM "collection"
            PIPELINE { JOIN "other" AS "joined" ON localId == foreignId }
            """);
        var stage = ast.Pipeline!.Children.OfType<AstStageJoin>().Single();

        Assert.That(stage.AsField, Is.EqualTo("joined"));
    }

    [Test]
    public void BucketAddOverloadsPreserveInvariantBucketText()
    {
        var stage = new AstStageBucket();
        stage.AddBucket("other");
        stage.AddBucket(2L);
        stage.AddBucket(1.5d);

        Assert.That(stage.Buckets, Is.EqualTo(new[] { "other", "2", "1.5" }));
    }
}
