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
using Rms.Risk.Mango.Pivot.UI.Controls;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
internal class MultiSelectDropdownTests
{
    [Test]
    public async Task SelectionParametersDoNotNotifyButUserChangesAreAwaited()
    {
        var activator = new CapturingActivator();
        await using var provider = new ServiceCollection().AddLogging()
            .AddSingleton<IComponentActivator>(activator).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var notifications = new List<string[]>();
            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var callback = EventCallback.Factory.Create<HashSet<string>>(new object(), async values =>
            {
                notifications.Add(values.OrderBy(x => x).ToArray());
                await completion.Task;
            });
            await renderer.RenderComponentAsync<MultiSelectCheckboxDropdown>(ParameterView.FromDictionary(
                new Dictionary<string, object?>
                {
                    ["DropdownValues"] = new List<string> { "a", "b" },
                    ["SelectedValues"] = new HashSet<string> { "a" },
                    ["SelectedValuesChanged"] = callback,
                    ["SelectAllByDefault"] = false
                }));
            var dropdown = (MultiSelectCheckboxDropdown)activator.Component!;
            Assert.That(notifications, Is.Empty);

            var update = dropdown.ItemCheckboxClicked("b", true);
            Assert.That(update.IsCompleted, Is.False);
            Assert.That(notifications, Has.Count.EqualTo(1));
            Assert.That(notifications[0], Is.EqualTo(new[] { "a", "b" }));
            completion.SetResult();
            await update;

            await dropdown.SetParametersAsync(ParameterView.FromDictionary(
                new Dictionary<string, object?> { ["SelectedValues"] = new HashSet<string> { "b" } }));
            Assert.That(dropdown.SelectedValues, Is.EquivalentTo(new[] { "b" }));
            Assert.That(notifications, Has.Count.EqualTo(1));
        });
    }

    private sealed class CapturingActivator : IComponentActivator
    {
        public IComponent? Component { get; private set; }

        public IComponent CreateInstance(Type componentType) =>
            Component = (IComponent)Activator.CreateInstance(componentType)!;
    }
}
