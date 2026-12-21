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
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Moq;
using Rms.Risk.Mango.Pivot.UI.Forms;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
internal class FormFileUploadButtonTests
{
    [Test]
    public async Task OnInputFileChange_IgnoresEmptySelection_AndForwardsSelectedFile()
    {
        var invocations = 0;
        InputFileChangeEventArgs? received = null;
        var activator = new CapturingActivator();
        await using var provider = new ServiceCollection()
            .AddLogging()
            .AddSingleton(Mock.Of<IJSRuntime>())
            .AddSingleton<IComponentActivator>(activator)
            .BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var callback = EventCallback.Factory.Create<InputFileChangeEventArgs>(new object(), args =>
            {
                invocations++;
                received = args;
            });

            await renderer.RenderComponentAsync<FormFileUploadButton>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["OnFileUploaded"] = callback
            }));

            var component = activator.Button!;
            var handler = typeof(FormFileUploadButton).GetMethod("OnInputFileChange", BindingFlags.Instance | BindingFlags.NonPublic)!;

            var emptyArgs = new InputFileChangeEventArgs([]);
            await (Task)handler.Invoke(component, [emptyArgs])!;
            Assert.That(invocations, Is.Zero);
            Assert.That(received, Is.Null);

            var file = Mock.Of<IBrowserFile>();
            var selectedArgs = new InputFileChangeEventArgs([file]);
            await (Task)handler.Invoke(component, [selectedArgs])!;
            Assert.That(invocations, Is.EqualTo(1));
            Assert.That(received, Is.SameAs(selectedArgs));
        });
    }

    private sealed class CapturingActivator : IComponentActivator
    {
        public FormFileUploadButton? Button { get; private set; }

        public IComponent CreateInstance(Type componentType)
        {
            var instance = (IComponent)Activator.CreateInstance(componentType)!;
            if (instance is FormFileUploadButton button)
                Button = button;
            return instance;
        }
    }
}
