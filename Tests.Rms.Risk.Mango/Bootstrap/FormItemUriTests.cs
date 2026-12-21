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
using Rms.Risk.Mango.Pivot.UI.Forms;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
internal class FormItemUriTests
{
    [Test]
    public async Task ValueUpdatesOnlyNotifyForUserChangesAndAwaitCallback()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Uri? notifiedValue = null;
        var notifications = 0;
        var activator = new CapturingActivator();
        await using var provider = new ServiceCollection().AddLogging()
            .AddSingleton<IComponentActivator>(activator).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var callback = EventCallback.Factory.Create<Uri?>(new object(), async value =>
            {
                notifications++;
                notifiedValue = value;
                await completion.Task;
            });
            await renderer.RenderComponentAsync<FormItemUri>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["ValueChanged"] = callback
            }));
            var component = activator.FormItemUri!;

            await component.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Value"] = new Uri("https://example.test/initial")
            }));
            Assert.That(notifications, Is.Zero);

            var handler = typeof(FormItemUri).GetMethod("SetUrlAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
            await (Task)handler.Invoke(component, ["https://example.test/initial"])!;
            Assert.That(notifications, Is.Zero);

            var update = (Task)handler.Invoke(component, ["https://example.test/updated"])!;
            Assert.That(update.IsCompleted, Is.False);
            Assert.That(notifications, Is.EqualTo(1));
            Assert.That(notifiedValue, Is.EqualTo(new Uri("https://example.test/updated")));
            completion.SetResult();
            await update;
            Assert.That(component.Value, Is.EqualTo(notifiedValue));
        });
    }

    private sealed class CapturingActivator : IComponentActivator
    {
        public FormItemUri? FormItemUri { get; private set; }

        public IComponent CreateInstance(Type componentType)
        {
            var instance = (IComponent)Activator.CreateInstance(componentType)!;
            if (instance is FormItemUri formItemUri)
                FormItemUri = formItemUri;
            return instance;
        }
    }
}
