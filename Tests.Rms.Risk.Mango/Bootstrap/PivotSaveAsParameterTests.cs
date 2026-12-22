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
using Rms.Risk.Mango.Pivot.UI.Pivot;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
internal class PivotSaveAsParameterTests
{
    [Test]
    public async Task DialogsKeepSeparateValuesAndNotifyUserChanges()
    {
        var activator = new CapturingActivator();
        await using var provider = new ServiceCollection().AddLogging()
            .AddSingleton<IComponentActivator>(activator).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var changes = new List<string>();
            var callback = EventCallback.Factory.Create<string>(new object(), (string value) => changes.Add(value));
            await renderer.RenderComponentAsync<PivotSaveAsComponent>(ParameterView.FromDictionary(
                new Dictionary<string, object?>
                {
                    ["Name"] = new PivotSaveAsComponent.StringParameter { Parameter = "first" },
                    ["NameChanged"] = callback,
                    ["GroupChanged"] = callback,
                    ["MagicChanged"] = callback
                }));
            var first = (PivotSaveAsComponent)activator.Component!;
            await renderer.RenderComponentAsync<PivotSaveAsComponent>(ParameterView.FromDictionary(
                new Dictionary<string, object?>
                {
                    ["Name"] = new PivotSaveAsComponent.StringParameter { Parameter = "second" }
                }));
            var second = (PivotSaveAsComponent)activator.Component!;
            Assert.That(changes, Is.Empty);

            await InvokeAsync(first, "SetNameAsync", "changed");
            await InvokeAsync(first, "SelectGroup", "group");
            await InvokeAsync(first, "SetMagicAsync", "secret");
            await InvokeAsync(first, "SetNameAsync", "changed");

            Assert.That(changes, Is.EqualTo(new[] { "changed", "group", "secret" }));
            Assert.That(first.Name.Parameter, Is.EqualTo("changed"));
            Assert.That(second.Name.Parameter, Is.EqualTo("second"));
            Assert.That(second.Group.Parameter, Is.Empty);
            Assert.That(second.Magic.Parameter, Is.Empty);
        });
    }

    private static Task InvokeAsync(PivotSaveAsComponent component, string method, string value) =>
        (Task)typeof(PivotSaveAsComponent).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(component, [value])!;

    private sealed class CapturingActivator : IComponentActivator
    {
        public IComponent? Component { get; private set; }

        public IComponent CreateInstance(Type componentType) =>
            Component = (IComponent)Activator.CreateInstance(componentType)!;
    }
}
