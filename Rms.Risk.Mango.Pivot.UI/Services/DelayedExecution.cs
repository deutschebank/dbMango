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
﻿using System.Reflection;
using log4net;

namespace Rms.Risk.Mango.Pivot.UI.Services;

/// <summary>
/// Execute action only after a delay. Any subsequent calls will cancel the previous action and restart the timer.
/// </summary>
public class DelayedExecution : IDisposable
{
    private static readonly ILog _log = LogManager.GetLogger(MethodBase.GetCurrentMethod()!.DeclaringType!);

    // ReSharper disable once FieldCanBeMadeReadOnly.Global
    // ReSharper disable once ConvertToConstant.Global
    // ReSharper disable once MemberCanBePrivate.Global
    /// <summary>Default delay in milliseconds when no explicit delay is supplied.</summary>
    public static int DefaultDelayMSec = 3000;

    private readonly TimeSpan                 _delay;
    private readonly Lock                     _syncObject = new();
    private          CancellationTokenSource? _tokenSource;
    private          bool                     _disposed;

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="delay"></param>
    public DelayedExecution( TimeSpan delay = default)
    {
        if ( delay == TimeSpan.Zero )
            delay = TimeSpan.FromMilliseconds( DefaultDelayMSec );
        _delay = delay;
    }

    /// <summary>
    /// Execute action only after a delay. Any subsequent calls will cancel the previous action and restart the timer.
    /// </summary>
    public void Run( Action<CancellationToken> action, string description, CancellationToken token = default ) =>
        Run(ct =>
        {
            action(ct);
            return Task.CompletedTask;
        }, description, token);

    /// <summary>
    /// Execute action only after a delay. Any subsequent calls will cancel the previous action and restart the timer.
    /// </summary>
    public void Run( Func<CancellationToken, Task> action, string description, CancellationToken token = default )
    {
        lock ( _syncObject )
        {
            if (_disposed)
                return;

            CancelCurrentLocked();

            var cts = CancellationTokenSource.CreateLinkedTokenSource(token);
            _tokenSource = cts;
            var newToken = cts.Token;
            Task.Run( async () =>
            {
                try
                {
                    await Task.Delay(_delay, newToken);
                    if (newToken.IsCancellationRequested)
                        return;
                    await action(newToken);
                }
                catch (OperationCanceledException)
                {
                    // ignore
                }
                catch (Exception ex)
                {
                    _log.Error($"Delayed execution Task=\"{description}\" failed with: {ex.Message}", ex);
                }
                finally
                {
                    lock (_syncObject)
                    {
                        if (ReferenceEquals(_tokenSource, cts))
                            _tokenSource = null;
                    }
                    cts.Dispose();
                }
            }, newToken );
        }
    }

    /// <summary>Cancels any pending scheduled execution.</summary>
    public void Cancel()
    {
        lock (_syncObject)
        {
            CancelCurrentLocked();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_syncObject)
        {
            _disposed = true;
            CancelCurrentLocked();
        }
    }

    private void CancelCurrentLocked()
    {
        if (_tokenSource == null)
            return;

        try
        {
            _tokenSource.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
        _tokenSource = null;
    }

}