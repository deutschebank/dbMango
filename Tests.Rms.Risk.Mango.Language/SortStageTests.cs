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
internal class SortStageTests
{
    [Test]
    public void SortStageSerializesAscendingAndDescendingFields()
    {
        var stage = new AstStageSortBy([
            new AstSortField("created", AstSortField.SortOrder.Descending),
            new AstSortField("name", AstSortField.SortOrder.Ascending)
        ]);

        Assert.Multiple(() =>
        {
            Assert.That(stage.Fields, Has.Count.EqualTo(2));
            Assert.That(stage.AsJson()!.ToJsonString(), Is.EqualTo("{\"$sort\":{\"created\":-1,\"name\":1}}"));
        });
    }

    [Test]
    public void SortFieldNormalizesDollarPrefixedName()
    {
        var field = new AstSortField("$score", AstSortField.SortOrder.Ascending);

        Assert.That(field.Name, Is.EqualTo("score"));
    }
}
