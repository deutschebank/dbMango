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
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Rms.Service.Bootstrap.Health;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
internal class HealthCheckResponseWriterTests
{
    [Test]
    public async Task WriteResponse_WritesJsonStatusAndEntryDetails()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        var report = new HealthReport(new Dictionary<string, HealthReportEntry>
        {
            ["mongo"] = new(HealthStatus.Healthy, "Connected", TimeSpan.Zero, null, new Dictionary<string, object> { ["host"] = "local" })
        }, HealthStatus.Healthy, TimeSpan.Zero);

        await HealthCheckResponseWriter.WriteResponse(context, report);
        context.Response.Body.Position = 0;
        var text = await new StreamReader(context.Response.Body).ReadToEndAsync();

        Assert.That(context.Response.ContentType, Is.EqualTo("application/json; charset=utf-8"));
        Assert.That(text, Does.Contain("\"status\": \"Healthy\""));
        Assert.That(text, Does.Contain("\"mongo\""));
        Assert.That(text, Does.Contain("\"Connected\""));
    }
}
