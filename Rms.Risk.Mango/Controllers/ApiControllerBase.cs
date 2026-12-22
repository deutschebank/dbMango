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
using Microsoft.AspNetCore.Mvc;

namespace Rms.Risk.Mango.Controllers;

/// <summary>Shared base controller providing safe request-body reading and uniform error logging/response handling.</summary>
public abstract class ApiControllerBase(ILogger logger) : ControllerBase
{
    /// <summary>Reads the UTF-8 request body stream to the end.</summary>
    protected async Task<string> ReadRequestBodyAsync()
    {
        using var reader = new StreamReader(Request.Body, Encoding.UTF8);
        return await reader.ReadToEndAsync();
    }

    /// <summary>Executes a synchronous controller action and maps unhandled exceptions to a uniform JSON error response.</summary>
    protected ActionResult<T> ExecuteSafe<T>(
        Func<ActionResult<T>> action,
        string                logMessage,
        string                clientError,
        int                   errorStatusCode = StatusCodes.Status500InternalServerError)
    {
        try
        {
            return action();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "{Message}", logMessage);
            return CreateErrorResult(errorStatusCode, clientError);
        }
    }

    /// <summary>Executes an asynchronous controller action and maps unhandled exceptions to a uniform JSON error response.</summary>
    protected async Task<ActionResult<T>> ExecuteSafeAsync<T>(
        Func<Task<ActionResult<T>>> action,
        string                      logMessage,
        string                      clientError,
        int                         errorStatusCode = StatusCodes.Status500InternalServerError)
    {
        try
        {
            return await action();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "{Message}", logMessage);
            return CreateErrorResult(errorStatusCode, clientError);
        }
    }

    private ObjectResult CreateErrorResult(int statusCode, string clientError)
        => statusCode == StatusCodes.Status400BadRequest
            ? BadRequest(new { error = clientError })
            : StatusCode(statusCode, new { error = clientError });
}
