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
﻿using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Rms.Service.Bootstrap.Health;

/// <summary>
/// The StartupHealthCheck reports the completion of the long-running startup task and exposes the
/// StartupCompleted property that gets set by the background service
/// </summary>
public class StartupHealthCheck : IHealthCheck
{
    private static volatile bool _isReady;

    /// <summary>
    /// True if startup is complete
    /// </summary>
    public static bool StartupCompleted
    {
        get => _isReady;
        set => _isReady = value;
    }

    /// <inheritdoc />
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        if (StartupCompleted)
        {
            return Task.FromResult(HealthCheckResult.Healthy("The startup task has completed."));
        }

        return Task.FromResult(HealthCheckResult.Unhealthy("That startup task is still running."));
    }
}