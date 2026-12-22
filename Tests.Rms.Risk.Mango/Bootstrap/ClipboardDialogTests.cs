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
using Blazored.Modal;
using Blazored.Modal.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Moq;
using Rms.Risk.Mango.Pivot.UI.Controls;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
internal class ClipboardDialogTests
{
    [TestCase(false)]
    [TestCase(true)]
    public async Task TableCopy_LogsAndPropagatesClipboardFailure(bool fail)
    {
        var logger = new Mock<ILogger<TableControl>>();
        var js = new TestJavaScript(fail);
        var component = new TableControl();
        typeof(TableControl).GetProperty("JsRuntime", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!
            .SetValue(component, js);
        typeof(TableControl).GetProperty("Logger", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!
            .SetValue(component, logger.Object);
        var method = typeof(TableControl).GetMethod("CopyToClipboard", BindingFlags.Instance | BindingFlags.NonPublic)!;

        Task Copy() => (Task)method.Invoke(component, ["csv"])!;
        if (fail)
        {
            await Assert.ThrowsAsync<JSException>(Copy);
            logger.Verify(x => x.Log(LogLevel.Error, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(),
                It.IsAny<JSException>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
        }
        else
        {
            await Copy();
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Copy_ShowsSuccessOnlyWhenJavaScriptSucceeds(bool fail)
    {
        var modal = new Mock<IModalService>();
        var reference = new Mock<IModalReference>();
        reference.SetupGet(x => x.Result).Returns(Task.FromResult(ModalResult.Ok()));
        modal.Setup(x => x.Show<MessageBoxKeyValueComponent>(It.IsAny<string>(), It.IsAny<ModalParameters>(), It.IsAny<ModalOptions>()))
            .Returns(reference.Object);
        modal.Setup(x => x.Show<MessageBoxExceptionComponent>(It.IsAny<string>(), It.IsAny<ModalParameters>(), It.IsAny<ModalOptions>()))
            .Returns(reference.Object);
        var js = new TestJavaScript(fail);
        var component = new ModalDialogFooter { Modal = modal.Object };
        ParameterView.FromDictionary(new Dictionary<string, object?> { ["ShowCopy"] = true, ["CopyText"] = "text" }).SetParameterProperties(component);
        typeof(ModalDialogFooter).GetProperty("JsRuntime", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!
            .SetValue(component, js);

        var task = (Task)typeof(ModalDialogFooter).GetMethod("OnCopyAsync", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(component, null)!;
        await task;

        modal.Verify(x => x.Show<MessageBoxKeyValueComponent>(It.IsAny<string>(), It.IsAny<ModalParameters>(), It.IsAny<ModalOptions>()),
            fail ? Times.Never() : Times.Once());
        modal.Verify(x => x.Show<MessageBoxExceptionComponent>(It.IsAny<string>(), It.IsAny<ModalParameters>(), It.IsAny<ModalOptions>()),
            fail ? Times.Once() : Times.Never());
    }

    private sealed class TestJavaScript(bool fail) : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            if (fail)
                throw new JSException("clipboard failed");
            return new ValueTask<TValue>(default(TValue)!);
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            if (fail)
                throw new JSException("clipboard failed");
            return new ValueTask<TValue>(default(TValue)!);
        }
    }
}
