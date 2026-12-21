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
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Moq;
using Rms.Risk.Mango.Interfaces;
using Rms.Risk.Mango.Pages.Admin;
using Rms.Risk.Mango.Services;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
internal class AdminCommandsAuthorizationTests
{
    [Test]
    public async Task UrlSyncIgnoresAsynchronousJavaScriptFailures()
    {
        var auth = new TestAuthenticationProvider();
        var session = new Mock<IUserSession>();
        session.SetupGet(x => x.Database).Returns("db");
        session.SetupGet(x => x.DatabaseInstance).Returns("instance");
        session.SetupGet(x => x.Collection).Returns("collection");
        var activator = new CapturingActivator();
        var js = new FailingJavaScript();
        await using var provider = new ServiceCollection()
            .AddOptions()
            .AddLogging()
            .AddSingleton<IComponentActivator>(activator)
            .AddSingleton<AuthenticationStateProvider>(auth)
            .AddSingleton(Mock.Of<IAuthorizationService>())
            .AddSingleton(Mock.Of<ICommandListService>())
            .AddSingleton(session.Object)
            .AddSingleton<IJSRuntime>(js)
            .AddSingleton<NavigationManager, TestNavigation>()
            .BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync<TestAdminCommands>();
            var sync = typeof(AdminCommands).GetMethod("SyncUrl", BindingFlags.Instance | BindingFlags.NonPublic)!;
            sync.Invoke(activator.Component, null);
            Assert.That(js.Url, Is.EqualTo("http://localhost/admin/commands/db/instance/collection?command=Statistics"));
            js.Result.SetException(new JSException("URL update failed"));
            await Task.Yield();
            Assert.That(js.Result.Task.IsFaulted, Is.True);
            activator.Component!.Dispose();
        });
    }

    [Test]
    public async Task AuthenticationChangesRevokeAccessAndIgnoreStaleResults()
    {
        var auth = new TestAuthenticationProvider();
        var pending = new TaskCompletionSource<AuthorizationResult>();
        var authorization = new Mock<IAuthorizationService>();
        authorization.Setup(x => x.AuthorizeAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<object?>(), It.IsAny<string>()))
            .Returns((ClaimsPrincipal user, object? _, string policy) =>
                user.Identity?.Name == "pending" ? pending.Task :
                Task.FromResult(user.Identity?.Name == "admin"
                    ? AuthorizationResult.Success() : AuthorizationResult.Failed()));
        var session = new Mock<IUserSession>();
        session.SetupGet(x => x.Database).Returns("db");
        var activator = new CapturingActivator();
        var services = new ServiceCollection()
            .AddOptions()
            .AddLogging()
            .AddSingleton<IComponentActivator>(activator)
            .AddSingleton<AuthenticationStateProvider>(auth)
            .AddSingleton(authorization.Object)
            .AddSingleton(Mock.Of<ICommandListService>())
            .AddSingleton(session.Object)
            .AddSingleton(Mock.Of<IJSRuntime>())
            .AddSingleton<NavigationManager, TestNavigation>();
        await using var provider = services.BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync<TestAdminCommands>();
            var component = activator.Component!;
            auth.Change("admin");
            Assert.That(GetFlag(component, "_isAdmin"), Is.True);

            auth.Change("pending");
            Assert.That(GetFlag(component, "_isAdmin"), Is.False);

            auth.Change("anonymous");
            pending.SetResult(AuthorizationResult.Success());
            await Task.Yield();
            Assert.That(GetFlag(component, "_isAdmin"), Is.False);
            Assert.That(GetFlag(component, "_isWrite"), Is.False);
            Assert.That(GetFlag(component, "_isRead"), Is.False);

            component.Dispose();
            auth.Change("admin");
            Assert.That(GetFlag(component, "_isAdmin"), Is.False);
        });
    }

    private static bool GetFlag(AdminCommands component, string name) =>
        (bool)typeof(AdminCommands).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(component)!;

    private sealed class TestAdminCommands : AdminCommands
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder) { }
    }

    private sealed class CapturingActivator : IComponentActivator
    {
        public TestAdminCommands? Component { get; private set; }
        public IComponent CreateInstance(Type componentType) =>
            Component = (TestAdminCommands)Activator.CreateInstance(componentType)!;
    }

    private sealed class TestAuthenticationProvider : AuthenticationStateProvider
    {
        private AuthenticationState _state = State("anonymous");
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(_state);
        public void Change(string name)
        {
            _state = State(name);
            NotifyAuthenticationStateChanged(Task.FromResult(_state));
        }
        private static AuthenticationState State(string name) =>
            new(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, name)], "test")));
    }

    private sealed class TestNavigation : NavigationManager
    {
        public TestNavigation() => Initialize("http://localhost/", "http://localhost/admin/commands");
        protected override void NavigateToCore(string uri, bool forceLoad) => Uri = ToAbsoluteUri(uri).AbsoluteUri;
    }

    private sealed class FailingJavaScript : IJSRuntime
    {
        public TaskCompletionSource<object?> Result { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public string? Url { get; private set; }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            Url = args?[0] as string;
            return new ValueTask<TValue>(Result.Task.ContinueWith<TValue>(task =>
            {
                task.GetAwaiter().GetResult();
                return default!;
            }, TaskScheduler.Default));
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken token, object?[]? args)
        {
            Url = args?[0] as string;
            return new ValueTask<TValue>(Result.Task.ContinueWith<TValue>(task =>
            {
                task.GetAwaiter().GetResult();
                return default!;
            }, TaskScheduler.Default));
        }
    }
}
