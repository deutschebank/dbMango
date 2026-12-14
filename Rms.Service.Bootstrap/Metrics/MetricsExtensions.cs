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
﻿using OpenTelemetry.Metrics;

namespace Rms.Service.Bootstrap.Metrics;

/// <summary>Registers the service's standard telemetry metrics.</summary>
public static class MetricsExtensions
{
    /// <summary>Configures ASP.NET Core and HTTP client metrics with a Prometheus exporter.</summary>
    public static WebApplicationBuilder ConfigureStandardMetrics<T>(this WebApplicationBuilder builder, ServiceBootstrapOptions<T> options)
        where T : class
    {
        builder.Services
               .AddOpenTelemetry()
               .WithMetrics(meterBuilder =>
                {
                    meterBuilder
                       .AddAspNetCoreInstrumentation()
                       .AddHttpClientInstrumentation()
                       .AddPrometheusExporter();

                    options.ConfigureOpenTelemetry?.Invoke(meterBuilder);
                });
        return builder;
    }
}