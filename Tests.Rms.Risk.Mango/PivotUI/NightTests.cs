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
using System.Globalization;
using Rms.Risk.Mango.Pivot.UI.Services;

namespace Tests.Rms.Risk.Mango.PivotUI;

[TestFixture]
internal class NightTests
{
    [Test]
    public void RandomColorString_ReturnsRgbaComponentsInExpectedRanges()
    {
        var value = Night.RandomColorString();
        var tokens = value[5..^1].Split(',');

        Assert.That(value, Does.StartWith("rgba("));
        Assert.That(tokens, Has.Length.EqualTo(4));
        Assert.That(int.Parse(tokens[0]), Is.InRange(1, 255));
        Assert.That(int.Parse(tokens[1]), Is.InRange(1, 255));
        Assert.That(int.Parse(tokens[2]), Is.InRange(1, 255));
        Assert.That(double.Parse(tokens[3], CultureInfo.InvariantCulture), Is.InRange(0.3, 1.0));
    }

    [Test]
    public void ThemeColors_AreCssHexColors()
    {
        Assert.That(Night.Background, Does.Match("^#[0-9a-fA-F]{6}$"));
        Assert.That(Night.Headers, Does.Match("^#[0-9a-fA-F]{6}$"));
        Assert.That(Night.primary, Does.Match("^#[0-9a-fA-F]{6}$"));
    }
}
