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
using Rms.Risk.Mango.Pivot.Core;

namespace Tests.Rms.Risk.Mango.PivotCore;

[TestFixture]
internal class HighlightingTests
{
    [Test]
    public void Constructor_UsesDisabledUnboundedDefaults()
    {
        var highlighting = new Highlighting();

        Assert.That(highlighting.Mode, Is.EqualTo(Highlighting.HighlightingMode.Off));
        Assert.That(highlighting.MinBound, Is.EqualTo(double.MinValue));
        Assert.That(highlighting.MaxBound, Is.EqualTo(double.MaxValue));
    }

    [Test]
    public void Properties_PreserveConfiguredHeatMapBounds()
    {
        var highlighting = new Highlighting
        {
            Mode = Highlighting.HighlightingMode.HeatMap,
            MinBound = -10,
            MaxBound = 10
        };

        Assert.That(highlighting.Mode, Is.EqualTo(Highlighting.HighlightingMode.HeatMap));
        Assert.That(highlighting.MinBound, Is.EqualTo(-10));
        Assert.That(highlighting.MaxBound, Is.EqualTo(10));
    }
}
