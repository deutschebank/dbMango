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
internal class BucketStageTests
{
    [Test]
    public void PlainBucketSerializesBoundariesDefaultAndOutput()
    {
        var ast = LanguageParser.ParseScriptToAST("""
            FROM "collection"
            PIPELINE {
                BUCKET price BOUNDARIES 0, 10, 100 DEFAULT "other" LET quantity AS total
            }
            """);

        var stage = ast.Pipeline!.Children.OfType<AstStageBucket>().Single();

        Assert.Multiple(() =>
        {
            Assert.That(stage.Auto, Is.False);
            Assert.That(stage.Buckets, Is.EqualTo(new[] { "0", "10", "100" }));
            Assert.That(stage.AsJson()!.ToJsonString(), Does.Contain("$bucket").And.Contain("boundaries").And.Contain("other").And.Contain("total"));
        });
    }

    [Test]
    public void AutoBucketSerializesCountAndGranularity()
    {
        var ast = LanguageParser.ParseScriptToAST("""
            FROM "collection"
            PIPELINE {
                BUCKET AUTO price BUCKETS 5 GRANULARITY "R5"
            }
            """);

        var stage = ast.Pipeline!.Children.OfType<AstStageBucket>().Single();

        Assert.Multiple(() =>
        {
            Assert.That(stage.Auto, Is.True);
            Assert.That(stage.NumberOfBuckets, Is.EqualTo(5));
            Assert.That(stage.Granularity, Is.EqualTo("R5"));
            Assert.That(stage.AsJson()!.ToJsonString(), Does.Contain("$bucketAuto").And.Contain("granularity"));
        });
    }
}
