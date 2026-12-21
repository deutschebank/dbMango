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
using Microsoft.JSInterop;

namespace Tests.Rms.Risk.Mango.Services;

[TestFixture]
internal class BrowserInteropServiceTests
{
    private sealed class FakeJsRuntime : IJSRuntime
    {
        public List<(string Identifier, object?[]? Args)> Calls { get; } = [];
        public Func<string, object?[]?, object?>? Handler { get; set; }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            Calls.Add((identifier, args));
            if (Handler == null)
                return ValueTask.FromResult(default(TValue)!);

            return ValueTask.FromResult((TValue)Handler(identifier, args)!);
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            Calls.Add((identifier, args));
            if (Handler == null)
                return ValueTask.FromResult(default(TValue)!);

            return ValueTask.FromResult((TValue)Handler(identifier, args)!);
        }
    }

    [Test]
    public async Task ChangeUrlAsync_InvokesDashboardUtilsAndSwallowsJsErrors()
    {
        var js      = new FakeJsRuntime();
        var service = new BrowserInteropService(js);

        await service.ChangeUrlAsync("   ");
        Assert.AreEqual(0, js.Calls.Count);

        await service.ChangeUrlAsync("https://localhost/admin/roles/Trading");
        Assert.AreEqual(1, js.Calls.Count);
        Assert.AreEqual("DashboardUtils.ChangeUrl", js.Calls[0].Identifier);
        Assert.AreEqual("https://localhost/admin/roles/Trading", js.Calls[0].Args?[0]);

        js.Handler = (_, _) => throw new JSException("disconnected");
        await service.ChangeUrlAsync("https://localhost/admin/roles/Trading");
    }

    [Test]
    public async Task CopyToClipboardAsync_ReturnsTrueOnSuccessAndFalseOnJsException()
    {
        var js      = new FakeJsRuntime();
        var service = new BrowserInteropService(js);

        var ok = await service.CopyToClipboardAsync("hello");
        Assert.IsTrue(ok);
        Assert.AreEqual("navigator.clipboard.writeText", js.Calls[0].Identifier);

        js.Handler = (_, _) => throw new JSException("denied");
        var failed = await service.CopyToClipboardAsync("hello");
        Assert.IsFalse(failed);
    }

    [Test]
    public async Task ReadFromClipboardAsync_ReturnsValueOrNullOnFailure()
    {
        var js = new FakeJsRuntime
        {
            Handler = (_, _) => "pasted-text"
        };

        var service = new BrowserInteropService(js);
        Assert.AreEqual("pasted-text", await service.ReadFromClipboardAsync());

        js.Handler = (_, _) => throw new JSException("denied");
        Assert.IsNull(await service.ReadFromClipboardAsync());
    }

    [Test]
    public async Task LocalStorageJson_RoundTripsAndHandlesInvalidJson()
    {
        var storage = new Dictionary<string, string?>();
        var js = new FakeJsRuntime
        {
            Handler = (id, args) =>
            {
                if (id == "localStorage.setItem")
                {
                    storage[args![0]!.ToString()!] = args[1]?.ToString();
                    return null;
                }

                if (id == "localStorage.getItem")
                    return storage.GetValueOrDefault(args![0]!.ToString()!);

                return null;
            }
        };

        var service = new BrowserInteropService(js);
        await service.SetLocalStorageJsonAsync("k1", new SampleState("Trading", 25));

        var loaded = await service.GetLocalStorageJsonAsync<SampleState>("k1");
        Assert.IsNotNull(loaded);
        Assert.AreEqual("Trading", loaded!.Database);
        Assert.AreEqual(25, loaded.Limit);

        storage["k1"] = "{not valid json";
        var invalid = await service.GetLocalStorageJsonAsync<SampleState>("k1");
        Assert.IsNull(invalid);
    }

    private sealed record SampleState(string Database, int Limit);
}
