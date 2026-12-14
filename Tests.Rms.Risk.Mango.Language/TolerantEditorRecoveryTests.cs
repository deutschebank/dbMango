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
internal class TolerantEditorRecoveryTests
{
    [Test]
    public void MalformedStageProducesDiagnosticsWithoutSuppressingCompletions()
    {
        var analyzer = AfhEditorAnalyzerFactory.CreateAnalyzer();
        var result = analyzer.Analyze("FROM \"collection\" PIPELINE { WHERE }", 0, 35);

        Assert.Multiple(() =>
        {
            Assert.That(result.Diagnostics, Is.Not.Empty);
            Assert.That(result.Completions, Is.Not.Empty);
            Assert.That(result.IsValid, Is.False);
        });
    }

    [Test]
    public void PartialOptionsKeywordStillProducesAnalysis()
    {
        var analyzer = AfhEditorAnalyzerFactory.CreateAnalyzer();
        var result = analyzer.Analyze("FROM \"collection\" PIPELINE { SORT BY score OPT }", 0, 48);

        Assert.That(result.Completions, Is.Not.Empty);
    }
}
