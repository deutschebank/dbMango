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
internal class DateUtilTests
{
    [Test]
    public void DateToIntDate_UsesYearMonthDay()
    {
        Assert.That(DateUtil.DateToIntDate(new DateTime(2025, 2, 3)), Is.EqualTo(20250203));
    }

    [Test]
    public void UnixEpochConversions_RoundTripMilliseconds()
    {
        var value = DateUtil.FromMillisecondsSinceUnixEpoch(123456789);

        Assert.That(DateUtil.ToMillisecondsSinceUnixEpoch(value), Is.EqualTo(123456789));
    }

    [Test]
    public void RoundTime_RemovesSubsecondPrecision()
    {
        var value = DateUtil.RoundTime(new DateTime(2025, 2, 3, 4, 5, 6, 789, DateTimeKind.Utc));

        Assert.That(value, Is.EqualTo(new DateTime(2025, 2, 3, 4, 5, 6, DateTimeKind.Utc)));
    }
}
