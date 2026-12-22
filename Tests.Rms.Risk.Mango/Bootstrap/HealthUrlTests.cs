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
using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Moq;
using Rms.Risk.Mango.Interfaces;
using Rms.Risk.Mango.Pages.Admin;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
internal class HealthUrlTests
{
    [TestCase(false)]
    [TestCase(true)]
    public async Task SyncUrlIgnoresJavaScriptFailures(bool fail)
    {
        var session = new Mock<IUserSession>();
        session.SetupGet(x => x.Database).Returns("db name");
        session.SetupGet(x => x.DatabaseInstance).Returns("instance");
        var javaScript = new TestJavaScript(fail);
        var page = new Health();
        SetInjected(page, "NavigationManager", new TestNavigation());
        SetInjected(page, "UserSession", session.Object);
        SetInjected(page, "JsRuntime", javaScript);

        var sync = typeof(Health).GetMethod("SyncUrlAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
        await (Task)sync.Invoke(page, null)!;
        Assert.That(javaScript.Identifier, Is.EqualTo("DashboardUtils.ChangeUrl"));
        Assert.That(javaScript.Url, Is.EqualTo("http://localhost/admin/db-health/db%20name/instance"));
    }

    private static void SetInjected(Health page, string name, object value) =>
        typeof(Health).GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .SetValue(page, value);

    private sealed class TestNavigation : NavigationManager
    {
        public TestNavigation() => Initialize("http://localhost/", "http://localhost/admin/db-health");
        protected override void NavigateToCore(string uri, bool forceLoad) => Uri = ToAbsoluteUri(uri).AbsoluteUri;
    }

    private sealed class TestJavaScript(bool fail) : IJSRuntime
    {
        public string? Identifier { get; private set; }
        public string? Url { get; private set; }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            Identifier = identifier;
            Url = (string)args![0]!;
            return fail
                ? ValueTask.FromException<TValue>(new JSException("URL update failed"))
                : ValueTask.FromResult(default(TValue)!);
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken token, object?[]? args)
        {
            Identifier = identifier;
            Url = (string)args![0]!;
            return fail
                ? ValueTask.FromException<TValue>(new JSException("URL update failed"))
                : ValueTask.FromResult(default(TValue)!);
        }
    }
}
