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
using Moq;
using Rms.Risk.Mango.Interfaces;
using Rms.Risk.Mango.Pivot.UI.Controls;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
internal class CollectionsListSelectionTests
{
    [Test]
    public async Task SelectionParametersDoNotNotifyAndBulkActionsAwaitChanges()
    {
        var activator = new CapturingActivator();
        await using var provider = new ServiceCollection().AddLogging()
            .AddSingleton<IComponentActivator>(activator)
            .AddSingleton(Mock.Of<IUserSession>())
            .AddSingleton(Mock.Of<IMongoCollectionStatsService>())
            .BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var changes = new List<string[]>();
            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var callback = EventCallback.Factory.Create<List<string>>(new object(), async values =>
            {
                changes.Add(values.ToArray());
                await completion.Task;
            });
            await renderer.RenderComponentAsync<CollectionsList>(ParameterView.FromDictionary(
                new Dictionary<string, object?>
                {
                    ["Collections"] = new List<string> { "Alpha", "Beta-Meta", "Gamma-Cache" },
                    ["Selection"] = new List<string> { "Alpha", "Missing" },
                    ["SelectionChanged"] = callback,
                    ["ShowStats"] = false,
                    ["ShowSearch"] = false,
                    ["Multiselect"] = true
                }));
            var list = activator.Component!;
            Assert.That(changes, Is.Empty);
            Assert.That(list.Selection, Is.EqualTo(new[] { "Alpha" }));

            var selectMeta = list.SelectMeta();
            Assert.That(selectMeta.IsCompleted, Is.False);
            Assert.That(changes, Has.Count.EqualTo(1));
            Assert.That(changes[0], Is.EqualTo(new[] { "Beta-Meta" }));
            completion.SetResult();
            await selectMeta;

            await list.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Selection"] = new List<string> { "Gamma-Cache" }
            }));
            Assert.That(list.Selection, Is.EqualTo(new[] { "Gamma-Cache" }));
            Assert.That(changes, Has.Count.EqualTo(1));
            await list.SelectAll();
            Assert.That(changes[1], Is.EqualTo(new[] { "Alpha", "Beta-Meta", "Gamma-Cache" }));
            await list.SelectNone();
            Assert.That(changes[2], Is.Empty);
        });
    }

    private sealed class CapturingActivator : IComponentActivator
    {
        public CollectionsList? Component { get; private set; }

        public IComponent CreateInstance(Type componentType)
        {
            var component = (IComponent)Activator.CreateInstance(componentType)!;
            if (component is CollectionsList list)
                Component = list;
            return component;
        }
    }
}
