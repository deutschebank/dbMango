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
internal class FacetStageTests
{
    [Test]
    public void MultipleFacetPipelinesSerializeWithTheirNames()
    {
        var ast = LanguageParser.ParseScriptToAST("""
            FROM "collection"
            PIPELINE {
                FACET active PIPELINE { WHERE status == "active" }, recent PIPELINE { SORT BY created DESC }
            }
            """);

        var stage = ast.Pipeline!.Children.OfType<AstStageFacet>().Single();
        var json = stage.AsJson()!.ToJsonString();

        Assert.Multiple(() =>
        {
            Assert.That(stage.Pipelines.Select(pipeline => pipeline.Name), Is.EqualTo(new[] { "active", "recent" }));
            Assert.That(json, Does.Contain("$facet").And.Contain("active").And.Contain("recent").And.Contain("$match").And.Contain("$sort"));
        });
    }
}
