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
using Rms.Risk.Mango.Pivot.Core.Models;

namespace Tests.Rms.Risk.Mango.PivotCore;

[TestFixture]
internal class SimpleTransposeTests
{
    [Test]
    public void Transpose_RotatesRowsAndHeaders()
    {
        var source = new ArrayBasedPivotData(["Metric", "First", "Second"]);
        source.Add(["row-a", 1, 2]);
        source.Add(["row-b", 3, 4]);

        var result = SimpleTranspose.Transpose(source)!;

        Assert.That(result.Headers, Is.EqualTo(new[] { "Metric", "row-a", "row-b" }));
        Assert.That(result.Count, Is.EqualTo(2));
        Assert.That(result.Get(0, 0), Is.EqualTo("First"));
        Assert.That(result.Get(2, 1), Is.EqualTo(4));
    }

    [Test]
    public void Transpose_ReturnsOriginalForSingleCellData()
    {
        var source = new ArrayBasedPivotData(["Only"]);
        source.Add(["value"]);

        Assert.That(SimpleTranspose.Transpose(source), Is.SameAs(source));
    }

    [Test]
    public void Transpose_ReturnsOriginalForDuplicateRowHeaders()
    {
        var source = new ArrayBasedPivotData(["Metric", "Value"]);
        source.Add(["duplicate", 1]);
        source.Add(["duplicate", 2]);

        Assert.That(SimpleTranspose.Transpose(source), Is.SameAs(source));
    }
}
