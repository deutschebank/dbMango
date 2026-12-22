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
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Rms.Risk.Mango.Language;


namespace Rms.Risk.Mango.Controllers
{
    /// <summary>Provides conversion and formatting endpoints for Aggregation for Humans.</summary>
    /// <param name="logger">Logger for invalid conversion requests.</param>
    [AllowAnonymous]
    [Route("api/[controller]")]
    [ApiController]
    public class AfhController(ILogger<AfhController> logger) : ApiControllerBase(logger)
    {
        /// <summary>Converts a MongoDB aggregation array to AFH script.</summary>
        [AllowAnonymous]
        [HttpPost("from-json-to-script")]
        [RequestSizeLimit(1_000_000)]
        [Produces("text/plain")]
        [ProducesErrorResponseType(typeof(JsonObject))]
        [ProducesResponseType(200)]
        [Consumes("application/json")]
        public ActionResult<string> FromJsonToScript([FromBody] JsonArray json)
            => ExecuteSafe<string>(
                () => LanguageParser.ParseAggregationJsonToAST("<collection name here>", json).AsText(),
                "AFH JSON to script conversion failed.",
                "Invalid AFH JSON input.",
                StatusCodes.Status400BadRequest);

        /// <summary>Converts an AFH script in the request body to a JSON pipeline.</summary>
        [AllowAnonymous]
        [HttpPost("from-script-to-json")]
        [RequestSizeLimit(1_000_000)]
        [Consumes("text/plain")]
        [ProducesErrorResponseType(typeof(JsonObject))]
        [ProducesResponseType(200)]
        public async Task<ActionResult<JsonArray>> FromScriptToJson()
        {
            var script = await ReadRequestBodyAsync();

            return ExecuteSafe<JsonArray>(
                () =>
                {
                    var ast  = LanguageParser.ParseScriptToAST(script);
                    var json = ast.AsJson();
                    return (JsonArray)json!;
                },
                "AFH script to JSON conversion failed.",
                "Invalid AFH script input.",
                StatusCodes.Status400BadRequest);
        }

        /// <summary>Formats an AFH script in the request body.</summary>
        [AllowAnonymous]
        [HttpPost("format")]
        [RequestSizeLimit(1_000_000)]
        [Consumes("text/plain")]
        [Produces("text/plain")]
        [ProducesErrorResponseType(typeof(JsonObject))]
        [ProducesResponseType(200)]
        public async Task<ActionResult<string>> Format()
        {
            var script = await ReadRequestBodyAsync();

            return ExecuteSafe<string>(
                () => LanguageParser.ParseScriptToAST(script).AsText(),
                "AFH formatting failed.",
                "Invalid AFH script input.",
                StatusCodes.Status400BadRequest);
        }
    }
}
