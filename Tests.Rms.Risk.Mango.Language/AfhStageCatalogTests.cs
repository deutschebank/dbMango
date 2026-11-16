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
using Rms.Risk.Mango.Language.AfhEditorAnalysis;

namespace Tests.Rms.Risk.Mango.Language;

[TestFixture]
internal class AfhStageCatalogTests
{
    [Test]
    public void CatalogContainsMetadataForEverySupportedStage()
    {
        var expectedStages = new[] { "WHERE", "ADD", "PROJECT", "GROUP", "SORT", "BUCKET", "FACET", "JOIN", "UNWIND", "REPLACE", "DO",
            "LIMIT", "SKIP", "COUNT", "SAMPLE", "SET", "UNSET", "UNION", "GRAPH", "GEO", "REDACT",
            "WINDOW", "DENSIFY", "FILL", "DOCUMENTS", "OUT", "MERGE", "SEARCH", "VECTOR", "RANK", "SCORE", "CHANGE", "SPLIT", "INSPECT" };

        Assert.Multiple(() =>
        {
            Assert.That(AfhStageCatalog.Stages.Keys, Is.EquivalentTo(expectedStages));
            Assert.That(AfhStageCatalog.Stages.Values, Is.All.Matches<AfhStageMetadata>(stage =>
                stage != null &&
                !string.IsNullOrWhiteSpace(stage.SyntaxPreview) &&
                !string.IsNullOrWhiteSpace(stage.CompletionTemplate) &&
                !string.IsNullOrWhiteSpace(stage.Description)));
        });
    }

    [Test]
    public void CatalogSupportsCaseInsensitiveStageLookup()
    {
        Assert.That(AfhStageCatalog.Stages.TryGetValue("join", out var stage), Is.True);
        Assert.That(stage, Is.Not.Null);
        Assert.That(stage!.CompletionTemplate, Is.EqualTo("JOIN \""));
    }
}
