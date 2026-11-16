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
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Rms.Risk.Mango.Pivot.UI.Controls;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
internal class TabControlTests
{
    [Test]
    public async Task DefaultSelectionUsesFirstSelectableTabAndNotifies()
    {
        var activator = new CapturingActivator();
        await using var provider = new ServiceCollection().AddLogging()
            .AddSingleton<IComponentActivator>(activator).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var changes = new List<string>();
            var callback = EventCallback.Factory.Create<string>(new object(), (string value) => changes.Add(value));
            var root = await renderer.RenderComponentAsync<TabControl>(ParameterView.FromDictionary(
                new Dictionary<string, object?>
                {
                    ["ActivePageChanged"] = callback,
                    ["ChildContent"] = (RenderFragment)(builder =>
                    {
                        builder.OpenComponent<TabPage>(0);
                        builder.AddAttribute(1, "Text", "Heading");
                        builder.AddAttribute(2, "IsSelectable", false);
                        builder.CloseComponent();
                        builder.AddContent(3, (RenderFragment)RenderTabs);
                    })
                }));

            var control = activator.Components.OfType<TabControl>().Single();
            Assert.That(control.ActivePage, Is.EqualTo("First"));
            Assert.That(changes, Is.EqualTo(new[] { "First" }));
            Assert.That(root.ToHtmlString(), Does.Contain("first-content").And.Not.Contain("second-content"));
        });
    }

    [Test]
    public async Task InitialAndChangedSelectionRenderWithoutNotifyingForParameters()
    {
        var activator = new CapturingActivator();
        await using var provider = new ServiceCollection().AddLogging()
            .AddSingleton<IComponentActivator>(activator).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var changes = new List<string>();
            var callback = EventCallback.Factory.Create<string>(new object(), (string value) => changes.Add(value));
            var root = await renderer.RenderComponentAsync<TabControl>(ParameterView.FromDictionary(
                new Dictionary<string, object?>
                {
                    ["ActivePage"] = "Second",
                    ["ActivePageChanged"] = callback,
                    ["ChildContent"] = (RenderFragment)RenderTabs
                }));
            var control = activator.Components.OfType<TabControl>().Single();
            var first = activator.Components.OfType<TabPage>().Single(x => x.Text == "First");

            Assert.That(root.ToHtmlString(), Does.Contain("second-content").And.Not.Contain("first-content"));
            Assert.That(changes, Is.Empty);

            var activate = typeof(TabControl).GetMethod("ActivatePage", BindingFlags.Instance | BindingFlags.NonPublic)!;
            await (Task)activate.Invoke(control, [first])!;
            await control.SetParametersAsync(ParameterView.Empty);
            Assert.That(root.ToHtmlString(), Does.Contain("first-content").And.Not.Contain("second-content"));
            Assert.That(changes, Is.EqualTo(new[] { "First" }));

            await control.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?> { ["ActivePage"] = "Second" }));
            Assert.That(root.ToHtmlString(), Does.Contain("second-content").And.Not.Contain("first-content"));
            Assert.That(changes, Has.Count.EqualTo(1));
        });
    }

    private static void RenderTabs(RenderTreeBuilder builder)
    {
        builder.OpenComponent<TabPage>(0);
        builder.AddAttribute(1, "Text", "First");
        builder.AddAttribute(2, "ChildContent", (RenderFragment)(child => child.AddContent(0, "first-content")));
        builder.CloseComponent();
        builder.OpenComponent<TabPage>(3);
        builder.AddAttribute(4, "Text", "Second");
        builder.AddAttribute(5, "ChildContent", (RenderFragment)(child => child.AddContent(0, "second-content")));
        builder.CloseComponent();
    }

    private sealed class CapturingActivator : IComponentActivator
    {
        public List<IComponent> Components { get; } = [];

        public IComponent CreateInstance(Type componentType)
        {
            var component = (IComponent)Activator.CreateInstance(componentType)!;
            Components.Add(component);
            return component;
        }
    }
}
