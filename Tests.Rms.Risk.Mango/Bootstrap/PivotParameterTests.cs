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
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Rms.Risk.Mango.Pivot.Core;
using Rms.Risk.Mango.Pivot.UI.Pivot;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
internal class PivotParameterTests
{
    [TestCase(typeof(PivotQueryComponent))]
    [TestCase(typeof(PivotOptionsComponent))]
    public async Task ChangedPivotParameterRendersUpdatedDefinition(Type componentType)
    {
        var activator = new CapturingActivator();
        await using var provider = new ServiceCollection().AddLogging()
            .AddSingleton<IComponentActivator>(activator)
            .AddSingleton<IJSRuntime, TestJavaScript>()
            .BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var first = new PivotDefinition { CustomQuery = "first-query", ColumnsOrder = ["first-column"] };
            var root = await renderer.RenderComponentAsync(componentType, Parameters(first));
            var component = (ComponentBase)activator.Component!;
            var firstValue = componentType == typeof(PivotQueryComponent) ? "first-query" : "first-column";
            var updatedValue = componentType == typeof(PivotQueryComponent) ? "updated-query" : "updated-column";
            Assert.That(root.ToHtmlString(), Does.Contain(firstValue));

            var second = new PivotDefinition { CustomQuery = "updated-query", ColumnsOrder = ["updated-column"] };
            await component.SetParametersAsync(Parameters(second));
            Assert.That(root.ToHtmlString(), Does.Contain(updatedValue));
            Assert.That(root.ToHtmlString(), Does.Not.Contain(firstValue));
        });
    }

    private static ParameterView Parameters(PivotDefinition pivot) =>
        ParameterView.FromDictionary(new Dictionary<string, object?> { ["Pivot"] = pivot });

    private sealed class CapturingActivator : IComponentActivator
    {
        public IComponent? Component { get; private set; }

        public IComponent CreateInstance(Type componentType) =>
            Component = (IComponent)Activator.CreateInstance(componentType)!;
    }

    private sealed class TestJavaScript : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            new(default(TValue)!);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            new(default(TValue)!);
    }
}
