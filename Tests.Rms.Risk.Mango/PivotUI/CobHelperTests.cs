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
internal class CobHelperTests
{
    [TestCase("2025-02-03")]
    [TestCase("03-02-2025")]
    [TestCase("2025-02-03 12:30:00")]
    public void ConvertStringToOffset_ParsesSupportedFormats(string value)
    {
        Assert.That(CobHelper.ConvertStringToOffset(value)!.Value.Date, Is.EqualTo(new DateTime(2025, 2, 3)));
    }

    [Test]
    public void ConvertStringToOffset_RejectsInvalidFormat()
    {
        Assert.That(CobHelper.ConvertStringToOffset("03/02/2025"), Is.Null);
    }

    [Test]
    public void WeekdaysBackward_SkipsWeekendDays()
    {
        Assert.That(CobHelper.WeekdaysBackward(new DateOnly(2025, 2, 3), 1), Is.EqualTo(new DateOnly(2025, 1, 31)));
    }
}
