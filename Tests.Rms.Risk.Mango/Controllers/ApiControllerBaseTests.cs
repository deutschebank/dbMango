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
internal class ApiControllerBaseTests
{
    private sealed class TestApiController(ILogger logger) : ApiControllerBase(logger)
    {
        public Task<string> ReadBody() => ReadRequestBodyAsync();

        public ActionResult<string> RunSafe(Func<ActionResult<string>> action, int statusCode = 500)
            => ExecuteSafe(action, "test failed", "client error", statusCode);

        public Task<ActionResult<string>> RunSafeAsync(Func<Task<ActionResult<string>>> action, int statusCode = 500)
            => ExecuteSafeAsync(action, "test async failed", "client async error", statusCode);
    }

    [Test]
    public async Task ReadRequestBodyAsync_ReadsUtf8Body()
    {
        var logger     = new Mock<ILogger>();
        var controller = new TestApiController(logger.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    Request =
                    {
                        Body = new MemoryStream(Encoding.UTF8.GetBytes("FROM trades"))
                    }
                }
            }
        };

        var body = await controller.ReadBody();
        Assert.AreEqual("FROM trades", body);
    }

    [Test]
    public void ExecuteSafe_ReturnsResultOnSuccessAndMapsStatusCodesOnFailure()
    {
        var logger     = new Mock<ILogger>();
        var controller = new TestApiController(logger.Object);

        var ok = controller.RunSafe(() => "ok");
        Assert.AreEqual("ok", ok.Value);

        var badRequest = controller.RunSafe(() => throw new InvalidOperationException("boom"), StatusCodes.Status400BadRequest);
        Assert.IsInstanceOf<BadRequestObjectResult>(badRequest.Result);

        var serverError = controller.RunSafe(() => throw new InvalidOperationException("boom"), StatusCodes.Status500InternalServerError);
        var obj         = serverError.Result as ObjectResult;
        Assert.IsNotNull(obj);
        Assert.AreEqual(StatusCodes.Status500InternalServerError, obj!.StatusCode);
    }

    [Test]
    public async Task ExecuteSafeAsync_HandlesSuccessAndException()
    {
        var logger     = new Mock<ILogger>();
        var controller = new TestApiController(logger.Object);

        var ok = await controller.RunSafeAsync(() => Task.FromResult<ActionResult<string>>("async-ok"));
        Assert.AreEqual("async-ok", ok.Value);

        var failed = await controller.RunSafeAsync(
            () => Task.FromException<ActionResult<string>>(new InvalidOperationException("boom")),
            StatusCodes.Status400BadRequest);

        Assert.IsInstanceOf<BadRequestObjectResult>(failed.Result);
    }
}
