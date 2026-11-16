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
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Rms.Risk.Mango.Controllers;

namespace Tests.Rms.Risk.Mango.Controllers;

[TestFixture]
internal class AfhEditorControllerTests
{
    [Test]
    public void Analyze_RejectsEmptyScript()
    {
        var result = Create().Analyze(new AnalysisRequest { Script = " " });

        Assert.That(result.Result, Is.TypeOf<BadRequestObjectResult>());
    }

    [Test]
    public void GetStage_ReturnsNotFoundForUnknownKeyword()
    {
        var result = Create().GetStage("NOT_A_STAGE");

        Assert.That(result.Result, Is.TypeOf<NotFoundObjectResult>());
    }

    [Test]
    public void GetStageKeywords_ReturnsSortedKeywords()
    {
        var result = Create().GetStageKeywords();
        var ok = (OkObjectResult)result.Result!;
        var values = ((IEnumerable<string>)ok.Value!).ToArray();

        Assert.That(values, Is.Ordered);
        Assert.That(values, Is.Not.Empty);
    }

    private static AfhEditorController Create() => new(Mock.Of<ILogger<AfhEditorController>>());
}
