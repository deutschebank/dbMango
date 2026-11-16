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
internal class NestedPipelineListenerTests
{
    [Test]
    public void MultipleFacetPipelinesRestoreTheOuterPipeline()
    {
        var ast = LanguageParser.ParseScriptToAST("""
            FROM "collection"
            PIPELINE {
                FACET first PIPELINE { WHERE first == true }, second PIPELINE { WHERE second == true }
                SORT BY created DESC
            }
            """);

        Assert.Multiple(() =>
        {
            Assert.That(ast.Pipeline!.Children.OfType<AstStageFacet>().Single().Pipelines, Has.Count.EqualTo(2));
            Assert.That(ast.Pipeline.Children.OfType<AstStageSortBy>().Count(), Is.EqualTo(1));
        });
    }

    [Test]
    public void NestedJoinPipelineDoesNotConsumeFollowingOuterStage()
    {
        var ast = LanguageParser.ParseScriptToAST("""
            FROM "collection"
            PIPELINE {
                JOIN "other" AS joined ON localId == foreignId PIPELINE { WHERE active == true }
                UNWIND entries
            }
            """);

        Assert.Multiple(() =>
        {
            Assert.That(ast.Pipeline!.Children.OfType<AstStageJoin>().Single().Pipeline, Is.Not.Null);
            Assert.That(ast.Pipeline.Children.OfType<AstStageUnwind>().Count(), Is.EqualTo(1));
        });
    }
}
