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
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Rms.Risk.Mango.Controllers;

namespace Tests.Rms.Risk.Mango.Controllers;

[TestFixture]
internal class AfhControllerTests
{
    [Test]
    public async Task FromScriptToJson_ReturnsBadRequestForInvalidScript()
    {
        var controller = Create();
        controller.ControllerContext = new() { HttpContext = new DefaultHttpContext() };
        controller.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes("invalid }"));

        var result = await controller.FromScriptToJson();

        Assert.That(result.Result, Is.TypeOf<BadRequestObjectResult>());
    }

    [Test]
    public async Task Format_ReturnsBadRequestForInvalidScript()
    {
        var controller = Create();
        controller.ControllerContext = new() { HttpContext = new DefaultHttpContext() };
        controller.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes("invalid }"));

        var result = await controller.Format();

        Assert.That(result.Result, Is.TypeOf<BadRequestObjectResult>());
    }

    [Test]
    public void FromJsonToScript_ReturnsBadRequestForInvalidInput()
    {
        var result = Create().FromJsonToScript(new System.Text.Json.Nodes.JsonArray(System.Text.Json.Nodes.JsonValue.Create("invalid")));

        Assert.That(result.Result, Is.TypeOf<BadRequestObjectResult>());
    }

    private static AfhController Create() => new(Mock.Of<ILogger<AfhController>>());
}
