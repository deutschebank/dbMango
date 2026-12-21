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
using Rms.Risk.Mango.Pivot.UI.Controls;
using Rms.Risk.Mango.Pivot.UI.Forms;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
internal class CodeEditorInteropTests
{
    [TestCase(typeof(FormCodeEditor))]
    [TestCase(typeof(TextEditorComponent))]
    public async Task EditorInitializesAndUpdatesChangedParameters(Type editorType)
    {
        var js = new TestJavaScript();
        var activator = new CapturingActivator();
        var services = new ServiceCollection().AddLogging()
            .AddSingleton<IJSRuntime>(js)
            .AddSingleton<IComponentActivator>(activator);
        await using var provider = services.BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync(editorType);
            var editor = (ComponentBase)activator.Component!;
            var editorRuntimeType = editor.GetType();
            var onAfterRender = editorRuntimeType.GetMethod("OnAfterRenderAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
            await (Task)onAfterRender.Invoke(editor, [true])!;
            await (Task)onAfterRender.Invoke(editor, [false])!;
            await editor.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Text"] = "updated",
                ["Readonly"] = true
            }));
            await (Task)onAfterRender.Invoke(editor, [false])!;

            Assert.That(js.Calls, Does.Contain("create"));
            Assert.That(js.Calls.Count(x => x == "DashboardUtils.CodeEditor_SetValue"), Is.GreaterThanOrEqualTo(2));
            Assert.That(js.Calls, Does.Contain("DashboardUtils.CodeEditor_SetParam"));
        });
    }

    [Test]
    public async Task FormEditorRevealsAfterUpdatingTextAndOnlyForNewRequests()
    {
        var js = new TestJavaScript();
        var activator = new CapturingActivator();
        await using var provider = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime>(js)
            .AddSingleton<IComponentActivator>(activator).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync<FormCodeEditor>();
            var editor = (FormCodeEditor)activator.Component!;
            var afterRender = typeof(FormCodeEditor).GetMethod("OnAfterRenderAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
            await (Task)afterRender.Invoke(editor, [true])!;
            await (Task)afterRender.Invoke(editor, [false])!;
            js.Calls.Clear();
            await editor.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?>
            { ["Text"] = "new text", ["RevealRange"] = (0, 3, 1L) }));
            await (Task)afterRender.Invoke(editor, [false])!;
            Assert.That(js.Calls, Is.EqualTo(new[] { "DashboardUtils.CodeEditor_SetValue", "reveal" }));
            Assert.That(js.RevealArguments, Is.EqualTo(new object[] { 0, 3, false }));
            await (Task)afterRender.Invoke(editor, [false])!;
            Assert.That(js.Calls.Count(x => x == "reveal"), Is.EqualTo(1));
            await editor.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?> { ["RevealRange"] = (0, 3, 2L), ["FocusOnReveal"] = true }));
            await (Task)afterRender.Invoke(editor, [false])!;
            Assert.That(js.Calls.Count(x => x == "reveal"), Is.EqualTo(2));
            Assert.That(js.RevealArguments, Is.EqualTo(new object[] { 0, 3, true }));
        });
    }

    [Test]
    public async Task FormEditorRefresh_ReportsJavaScriptFailure()
    {
        var js = new TestJavaScript { Fail = true };
        var component = new FormCodeEditor();
        typeof(FormCodeEditor).GetProperty("JsRuntime", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .SetValue(component, js);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(component.Refresh);
        Assert.That(error!.InnerException, Is.TypeOf<JSException>());
    }

    [TestCase(typeof(FormCodeEditor))]
    [TestCase(typeof(TextEditorComponent))]
    public async Task EditorParameterUpdate_PropagatesJavaScriptFailure(Type editorType)
    {
        var js = new TestJavaScript();
        var activator = new CapturingActivator();
        await using var provider = new ServiceCollection().AddLogging()
            .AddSingleton<IJSRuntime>(js)
            .AddSingleton<IComponentActivator>(activator)
            .BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync(editorType);
            var editor = (ComponentBase)activator.Component!;
            var afterRender = editorType.GetMethod("OnAfterRenderAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
            await (Task)afterRender.Invoke(editor, [true])!;
            await (Task)afterRender.Invoke(editor, [false])!;
            await editor.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Text"] = "new text" }));
            js.Fail = true;
            var error = await Assert.ThrowsAsync<InvalidOperationException>(async () => await (Task)afterRender.Invoke(editor, [false])!);
            Assert.That(error!.InnerException, Is.TypeOf<JSException>());
            js.Fail = false;
        });
    }

    [Test]
    public async Task FormEditorChangesLanguageReadsPendingTextAndDisposes()
    {
        var js = new TestJavaScript();
        var activator = new CapturingActivator();
        await using var provider = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime>(js)
            .AddSingleton<IComponentActivator>(activator).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync<FormCodeEditor>(ParameterView.FromDictionary(new Dictionary<string, object?> { ["MediaType"] = "text/x-afh" }));
            var editor = (FormCodeEditor)activator.Component!;
            var afterRender = typeof(FormCodeEditor).GetMethod("OnAfterRenderAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
            await (Task)afterRender.Invoke(editor, [true])!;
            await (Task)afterRender.Invoke(editor, [false])!;
            await editor.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?> { ["MediaType"] = "application/json" }));
            await (Task)afterRender.Invoke(editor, [false])!;
            Assert.That(js.Mode, Is.EqualTo("application/json"));
            Assert.That(await editor.GetText(), Is.EqualTo("pending editor text"));
            await editor.DisposeAsync();
            Assert.That(js.Calls, Does.Contain("dispose").And.Contain("release editor").And.Contain("release module")
                .And.Not.Contain("DashboardUtils.CodeEditor_Dispose"));
        });
    }

    [TestCase(typeof(FormCodeEditor), "UpdateScriptField")]
    [TestCase(typeof(TextEditorComponent), "UpdateTextField")]
    public async Task EditorUserInput_NotifiesWithoutRewritingEditor(Type editorType, string callbackMethod)
    {
        var js = new TestJavaScript();
        var activator = new CapturingActivator();
        await using var provider = new ServiceCollection().AddLogging()
            .AddSingleton<IJSRuntime>(js)
            .AddSingleton<IComponentActivator>(activator)
            .BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            string? changed = null;
            var callback = EventCallback.Factory.Create<string>(new object(), value => changed = value);
            await renderer.RenderComponentAsync(editorType, ParameterView.FromDictionary(
                new Dictionary<string, object?> { ["TextChanged"] = callback }));
            var editor = (ComponentBase)activator.Component!;
            var editorRuntimeType = editor.GetType();
            var afterRender = editorRuntimeType.GetMethod("OnAfterRenderAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
            await (Task)afterRender.Invoke(editor, [true])!;
            await (Task)afterRender.Invoke(editor, [false])!;
            var writes = js.Calls.Count(x => x == "DashboardUtils.CodeEditor_SetValue");

            var method = editorRuntimeType.GetMethod(callbackMethod) ?? editorRuntimeType.GetMethod("UpdateScriptField")!;
            await (Task)method.Invoke(editor, ["user text"])!;
            await (Task)afterRender.Invoke(editor, [false])!;
            Assert.That(changed, Is.EqualTo("user text"));
            Assert.That(js.Calls.Count(x => x == "DashboardUtils.CodeEditor_SetValue"), Is.EqualTo(writes));
        });
    }

    private sealed class CapturingActivator : IComponentActivator
    {
        public IComponent? Component { get; private set; }
        public IComponent CreateInstance(Type componentType) =>
            Component = (IComponent)Activator.CreateInstance(componentType)!;
    }

    private sealed class TestJavaScript : IJSRuntime
    {
        public List<string> Calls { get; } = [];
        public bool Fail { get; set; }
        public string? Mode { get; private set; }
        public object?[]? RevealArguments { get; private set; }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            Calls.Add(identifier);
            if (Fail)
                throw new JSException("editor failed");
            if (identifier == "DashboardUtils.CodeEditor_Dispose")
                throw new JSException("DashboardUtils.CodeEditor_Dispose is not a function.");
            if (identifier == "import" && typeof(TValue) == typeof(IJSObjectReference))
                return new ValueTask<TValue>((TValue)(object)new TestReference(this, true));
            if (identifier == "DashboardUtils.CodeEditor_SetParam" && args?[1] is "mode")
                Mode = (string)args[2]!;
            if (identifier == "DashboardUtils.CodeEditor_GetValue" && typeof(TValue) == typeof(string))
                return new ValueTask<TValue>((TValue)(object)"pending editor text");
            return new ValueTask<TValue>(default(TValue)!);
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            Calls.Add(identifier);
            if (Fail)
                throw new JSException("editor failed");
            return new ValueTask<TValue>(default(TValue)!);
        }

        private sealed class TestReference(TestJavaScript owner, bool module) : IJSObjectReference
        {
            public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
            {
                owner.Calls.Add(identifier);
                if (identifier == "reveal") owner.RevealArguments = args;
                if (owner.Fail) throw new JSException("editor failed");
                if (identifier == "create" && typeof(TValue) == typeof(IJSObjectReference))
                    return new ValueTask<TValue>((TValue)(object)new TestReference(owner, false));
                return new ValueTask<TValue>(default(TValue)!);
            }

            public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
            {
                owner.Calls.Add(identifier);
                if (identifier == "reveal") owner.RevealArguments = args;
                if (owner.Fail) throw new JSException("editor failed");
                return new ValueTask<TValue>(default(TValue)!);
            }

            public ValueTask DisposeAsync()
            {
                owner.Calls.Add(module ? "release module" : "release editor");
                return ValueTask.CompletedTask;
            }
        }
    }
}
