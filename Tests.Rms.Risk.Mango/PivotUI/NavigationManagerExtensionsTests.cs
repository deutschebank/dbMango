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
using Microsoft.AspNetCore.Components;
using Rms.Risk.Mango.Pivot.UI.Services;

namespace Tests.Rms.Risk.Mango.PivotUI;

[TestFixture]
internal class NavigationManagerExtensionsTests
{
    [Test]
    public void TryGetQueryString_ConvertsSupportedPrimitiveTypes()
    {
        var nav = new TestNavigationManager("https://localhost/page?count=12&amount=4.5&name=dbMango");

        Assert.That(nav.TryGetQueryString<int>("count"), Is.EqualTo(12));
        Assert.That(nav.TryGetQueryString<decimal>("amount"), Is.EqualTo(4.5m));
        Assert.That(nav.TryGetQueryString<string>("name"), Is.EqualTo("dbMango"));
    }

    [Test]
    public void TryGetQueryString_ReturnsDefaultForMissingOrInvalidValues()
    {
        var nav = new TestNavigationManager("https://localhost/page?count=no");

        Assert.That(nav.TryGetQueryString("count", 3), Is.EqualTo(3));
        Assert.That(nav.TryGetQueryString("missing", "fallback"), Is.EqualTo("fallback"));
    }

    [Test]
    public void GetQueryParameters_JoinsRepeatedValues()
    {
        var nav = new TestNavigationManager("https://localhost/page?tag=one&tag=two");

        Assert.That(nav.GetQueryParameters()["tag"], Is.EqualTo("one,two"));
    }

    private sealed class TestNavigationManager : NavigationManager
    {
        public TestNavigationManager(string uri) => Initialize("https://localhost/", uri);
        protected override void NavigateToCore(string uri, NavigationOptions options) { }
    }
}
