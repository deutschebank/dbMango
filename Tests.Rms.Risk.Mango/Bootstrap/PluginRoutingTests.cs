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
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Rms.Risk.Mango;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
internal class PluginRoutingTests
{
    [TestCase(true)]
    [TestCase(false)]
    public async Task ServerRoutesIncludePluginPagesOnlyWhenRegistered(bool includePlugin)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddRazorComponents().AddInteractiveServerComponents();
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        await using var app = builder.Build();
        app.UseRouting();
        app.Use(async (context, next) =>
        {
            if (context.GetEndpoint() == null)
            {
                await next(context);
                return;
            }
            await context.Response.WriteAsync($"{context.Request.RouteValues["DatabaseStr"]}|{context.Request.RouteValues["DatabaseInstanceStr"]}");
        });
        Program.MapComponents(app, includePlugin ? [typeof(TestPluginPage).Assembly] : []);
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        using var client = new HttpClient { BaseAddress = new Uri(address) };
        using var response = await client.GetAsync("/db/backup-meta/Forge%20UAT%20UK%20DE/Forge");
        Assert.That(response.StatusCode, Is.EqualTo(includePlugin ? HttpStatusCode.OK : HttpStatusCode.NotFound));
        if (includePlugin)
            Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo("Forge UAT UK DE|Forge"));
        using var hostResponse = await client.GetAsync("/login-failed");
        Assert.That(hostResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using var missingResponse = await client.GetAsync("/not-a-route");
        Assert.That(missingResponse.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }
}

/// <summary>Simulates a page provided by a plugin assembly.</summary>
[Route("/db/backup-meta/{DatabaseStr}/{DatabaseInstanceStr}")]
public sealed class TestPluginPage : ComponentBase
{
    /// <summary>Database route parameter.</summary>
    [Parameter] public string? DatabaseStr { get; set; }
    /// <summary>Instance route parameter.</summary>
    [Parameter] public string? DatabaseInstanceStr { get; set; }
}
