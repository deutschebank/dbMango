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
using Rms.Risk.Mango.Pivot.UI.Services;

namespace Tests.Rms.Risk.Mango.PivotUI;

[TestFixture]
internal class StringFilterTests
{
    [Test]
    public void IsMatch_RequiresAllWhitespaceSeparatedTermsIgnoringCase()
    {
        var filter = new StringFilter("alpha beta");

        Assert.That(filter.IsMatch("BETA alpha value"), Is.True);
        Assert.That(filter.IsMatch("alpha only"), Is.False);
    }

    [Test]
    public void IsMatch_SupportsWildcardAndSingleCharacterPatterns()
    {
        var filter = new StringFilter("report-?.json");

        Assert.That(filter.IsMatch("REPORT-a.json"), Is.True);
        Assert.That(filter.IsMatch("report-ab.json"), Is.False);
    }

    [Test]
    public void Filter_WithoutSearchTextReturnsAllInputs()
    {
        var values = new StringFilter().Filter(["one", "two"]).ToArray();

        Assert.That(values, Is.EqualTo(new[] { "one", "two" }));
    }
}
