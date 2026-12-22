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
﻿namespace Rms.Service.Bootstrap.Logging;

/// <summary>Registers the service's standard logging providers.</summary>
public static class LoggingExtensionMethods
{
    /// <summary>Adds Splunk, OpenTelemetry and console logging to the builder.</summary>
    public static WebApplicationBuilder ConfigureStandardLogging(this WebApplicationBuilder builder)
    {
            builder.Services
                   .AddLogging(loggingBuilder =>
                    {
                        loggingBuilder
                           .AddSplunkLogger()
                           .AddOpenTelemetry()
                           .AddSimpleConsole(o =>
                            {
                                o.IncludeScopes   = false;
                                o.SingleLine      = false;
                                o.UseUtcTimestamp = true;
                                o.TimestampFormat = "yyyy-MM-dd HH:mm:ss,fff ";
                            })
                            ;
                    });
            return builder;
        }
}