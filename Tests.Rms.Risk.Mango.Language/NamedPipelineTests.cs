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
internal class NamedPipelineTests
{
    [Test]
    public void NamedPipelineSerializesNameAndPipelineStages()
    {
        var pipeline = new AstPipeline([
            new AstStageWhere(new AstExpressionOperation("==", new AstExpressionVariable("active"), new AstExpressionBool(true)))
        ]);
        var namedPipeline = new AstNamedPipeline("$activeItems", pipeline);

        Assert.Multiple(() =>
        {
            Assert.That(namedPipeline.Name, Is.EqualTo("activeItems"));
            Assert.That(namedPipeline.Pipeline, Is.SameAs(pipeline));
            Assert.That(namedPipeline.AsJson()!.ToJsonString(), Is.EqualTo("{\"activeItems\":[{\"$match\":{\"active\":{\"$eq\":true}}}]}"));
        });
    }
}
