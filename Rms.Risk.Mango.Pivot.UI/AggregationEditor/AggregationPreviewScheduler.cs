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
namespace Rms.Risk.Mango.Pivot.UI.AggregationEditor;

/// <summary>Serializes debounced preview work and cancels superseded revisions.</summary>
public sealed class AggregationPreviewScheduler : IAsyncDisposable
{
    private readonly SemaphoreSlim _serial = new(1);
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    private CancellationTokenSource? _current;
    private readonly List<Task> _tasks = [];
    private bool _disposed;
    /// <summary>Creates a scheduler with an optional deterministic test clock.</summary>
    public AggregationPreviewScheduler(Func<TimeSpan, CancellationToken, Task>? delay = null) => _delay = delay ?? Task.Delay;
    /// <summary>Cancels old work immediately and schedules a new revision.</summary>
    public Task Schedule(Func<CancellationToken, Task> work, bool immediately = false)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Cancel();
        var source = new CancellationTokenSource();
        _current = source;
        var task = Run();
        _tasks.RemoveAll(t => t.IsCompleted);
        _tasks.Add(task);
        return task;

        async Task Run()
        {
            try
            {
                if (!immediately) await _delay(TimeSpan.FromMilliseconds(600), source.Token);
                await _serial.WaitAsync(source.Token);
                try { await work(source.Token); }
                finally { _serial.Release(); }
            }
            catch (OperationCanceledException) when (source.IsCancellationRequested) { }
            finally { source.Dispose(); }
        }
    }
    /// <summary>Cancels pending and running work.</summary>
    public void Cancel()
    {
        if (_current is { IsCancellationRequested: false } current)
        {
            try { current.Cancel(); }
            catch (ObjectDisposedException) { }
        }
        _current = null;
    }
    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        Cancel();
        await Task.WhenAll(_tasks);
        _serial.Dispose();
    }
}
