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
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;
using Moq;
using Rms.Service.Bootstrap.Security;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
internal class LogoutHandlerTests
{
    [Test]
    public async Task InitializeInactivityTimer_InvokesJavaScript()
    {
        var js = new TestJavaScript();
        var handler = CreateHandler(Mock.Of<ILogger<LogoutHandler>>());

        await handler.OnAfterRenderAsync(js);

        Assert.That(js.Identifier, Is.EqualTo("AuthHelper.initializeInactivityTimer"));
        Assert.That(js.Reference, Is.Not.Null);
        js.Reference!.Dispose();
    }

    [Test]
    public async Task InitializeInactivityTimer_LogsAndPropagatesJavaScriptFailure()
    {
        var logger = new Mock<ILogger<LogoutHandler>>();
        var js = new TestJavaScript { Failure = new JSException("timer failed") };
        var handler = CreateHandler(logger.Object);

        await Assert.ThrowsAsync<JSException>(() => handler.OnAfterRenderAsync(js));
        logger.Verify(x => x.Log(
            LogLevel.Error, It.IsAny<EventId>(),
            It.Is<It.IsAnyType>((state, _) => state != null && state.ToString()!.Contains("inactivity timer")),
            js.Failure, It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
    }

    private static LogoutHandler CreateHandler(ILogger<LogoutHandler> logger) =>
        new(new UserService(Mock.Of<IServerSideTokenStore>()), Options.Create(new SecuritySettings()),
            Mock.Of<NavigationManager>(), logger, Mock.Of<IServiceProvider>());

    private sealed class TestJavaScript : IJSRuntime
    {
        public string? Identifier { get; private set; }
        public DotNetObjectReference<LogoutHandler>? Reference { get; private set; }
        public JSException? Failure { get; init; }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            Identifier = identifier;
            Reference = args?[0] as DotNetObjectReference<LogoutHandler>;
            if (Failure is not null)
                throw Failure;
            return new ValueTask<TValue>(default(TValue)!);
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            Identifier = identifier;
            Reference = args?[0] as DotNetObjectReference<LogoutHandler>;
            if (Failure is not null)
                throw Failure;
            return new ValueTask<TValue>(default(TValue)!);
        }
    }
}
