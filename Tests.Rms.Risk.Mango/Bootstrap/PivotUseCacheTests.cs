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
using System.Reflection;
using Microsoft.AspNetCore.Components;
using Rms.Risk.Mango.Pivot.UI.Pivot;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
internal class PivotUseCacheTests
{
    [Test]
    public async Task CacheUpdatesNotifyOnlyForChangesAndAwaitCallback()
    {
        var updates = new List<bool>();
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var callback = EventCallback.Factory.Create<bool>(new object(), async value =>
        {
            updates.Add(value);
            await completion.Task;
        });
        var component = new PivotComponent();
        ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            ["UseCache"] = true,
            ["UseCacheChanged"] = callback
        }).SetParameterProperties(component);
        Assert.That(updates, Is.Empty);

        var handler = typeof(PivotComponent).GetMethod("SetUseCacheAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
        await (Task)handler.Invoke(component, [true])!;
        Assert.That(updates, Is.Empty);

        var update = (Task)handler.Invoke(component, [false])!;
        Assert.That(component.UseCache, Is.False);
        Assert.That(update.IsCompleted, Is.False);
        Assert.That(updates, Is.EqualTo(new[] { false }));
        completion.SetResult();
        await update;
    }
}
