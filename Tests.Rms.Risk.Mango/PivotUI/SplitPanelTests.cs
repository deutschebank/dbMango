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
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Moq;
using Rms.Risk.Mango.Pivot.UI.Controls;

namespace Tests.Rms.Risk.Mango.PivotUI;

[TestFixture]
internal class SplitPanelTests
{
    [TestCase("horizontal", "width")]
    [TestCase("vertical", "height")]
    public async Task ResizingWaitsForMeasurementAndStopsAfterAnOutsideRelease(string orientation, string dimension)
    {
        var measured = new TaskCompletionSource<double>();
        var js = new Mock<IJSRuntime>();
#pragma warning disable BL0016 // Configuring mocked interop, not issuing a JS call.
        js.Setup(x => x.InvokeAsync<double>("eval", It.IsAny<object?[]>()))
            .Returns(() => new ValueTask<double>(measured.Task));
#pragma warning restore BL0016
        var activator = new Capture();
        await using var services = new ServiceCollection().AddLogging().AddSingleton(js.Object)
            .AddSingleton<IComponentActivator>(activator).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<SplitPanel>(ParameterView.FromDictionary(new Dictionary<string, object?>
            { ["Orientation"] = orientation }));
            var panel = activator.Component!;
            var down = Invoke(panel, "OnMouseDown", new MouseEventArgs { ClientX = 100, ClientY = 100, Buttons = 1 });
            await Invoke(panel, "OnMouseMove", new MouseEventArgs { ClientX = 150, ClientY = 150, Buttons = 1 });
            await panel.SetParametersAsync(ParameterView.Empty);
            Assert.That(root.ToHtmlString(), Does.Contain($"{dimension}: 50%;"));
            measured.SetResult(1000);
            await down;
            await Invoke(panel, "OnMouseMove", new MouseEventArgs { ClientX = 200, ClientY = 200, Buttons = 1 });
            await panel.SetParametersAsync(ParameterView.Empty);
            Assert.That(root.ToHtmlString(), Does.Contain($"{dimension}: 60%;"));
            await Invoke(panel, "OnMouseMove", new MouseEventArgs { ClientX = 800, ClientY = 800, Buttons = 0 });
            await Invoke(panel, "OnMouseMove", new MouseEventArgs { ClientX = 900, ClientY = 900, Buttons = 1 });
            await panel.SetParametersAsync(ParameterView.Empty);
            Assert.That(root.ToHtmlString(), Does.Contain($"{dimension}: 60%;"));
        });
    }

    private static Task Invoke(SplitPanel panel, string method, MouseEventArgs args) =>
        typeof(SplitPanel).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(panel, [args]) as Task ?? Task.CompletedTask;

    private sealed class Capture : IComponentActivator
    {
        public SplitPanel? Component { get; private set; }
        public IComponent CreateInstance(Type type) => Component = (SplitPanel)Activator.CreateInstance(type)!;
    }
}
