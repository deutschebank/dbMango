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
using MongoDB.Bson;
using Rms.Risk.Mango.Pivot.Core;
using Rms.Risk.Mango.Pivot.Core.MongoDb;
using Rms.Risk.Mango.Pivot.UI.Services;

namespace Tests.Rms.Risk.Mango.PivotCore;

[TestFixture]
internal class ExtractedHelpersTests
{
    [Test]
    public void PivotColumnIndexBuilder_PreservesFirstIndexOnDuplicates()
    {
        var map = PivotColumnIndexBuilder.Build(["A", "b", "a", "B"], ignoreCase: true);

        Assert.That(map.Count, Is.EqualTo(2));
        Assert.That(map["A"], Is.EqualTo(0));
        Assert.That(map["b"], Is.EqualTo(1));
    }

    [Test]
    public void PivotColumnIndexBuilder_RespectsCaseSensitiveMode()
    {
        var map = PivotColumnIndexBuilder.Build(["A", "a"], ignoreCase: false);

        Assert.That(map.Count, Is.EqualTo(2));
        Assert.That(map["A"], Is.EqualTo(0));
        Assert.That(map["a"], Is.EqualTo(1));
    }

    [Test]
    public void BsonReadHelper_HandlesMissingNullAndTypedFields()
    {
        var doc = new BsonDocument
        {
            { "str", "hello" },
            { "nullVal", BsonNull.Value },
            { "num", 42 },
            { "flag", true },
            { "nested", new BsonDocument("k", 1) }
        };

        Assert.That(doc.GetString("str"), Is.EqualTo("hello"));
        Assert.That(doc.GetString("nullVal", "fallback"), Is.EqualTo("fallback"));
        Assert.That(doc.GetString("missing", "def"), Is.EqualTo("def"));
        Assert.That(doc.GetInt32("num"), Is.EqualTo(42));
        Assert.That(doc.GetNullableInt32("nullVal"), Is.Null);
        Assert.That(doc.GetNullableInt32("num"), Is.EqualTo(42));
        Assert.That(doc.GetBoolean("flag"), Is.True);
        Assert.That(doc.GetBoolean("missing"), Is.False);
        Assert.That(doc.GetDocument("nested")?["k"].AsInt32, Is.EqualTo(1));
        Assert.That(doc.GetDocument("missing"), Is.Null);
    }

    [Test]
    public void RetryHelper_AsyncDoesNotDelayAfterFinalAttempt()
    {
        var attempts = 0;
        var sw = System.Diagnostics.Stopwatch.StartNew();

        Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await RetryHelper.DoWithRetriesAsync<int>(
                () =>
                {
                    attempts++;
                    throw new InvalidOperationException("boom");
                },
                retries: 1,
                delay: TimeSpan.FromSeconds(10)));

        sw.Stop();
        Assert.That(attempts, Is.EqualTo(1));
        Assert.That(sw.Elapsed, Is.LessThan(TimeSpan.FromSeconds(2)));
    }

    [Test]
    public void UndoRedoHistory_RespectsMaxEntriesAndRevisions()
    {
        var history = new UndoRedoHistory<string>(maxEntries: 2);
        var current = "v0";

        history.Push(current); current = "v1";
        history.Push(current); current = "v2";
        history.Push(current); current = "v3";

        Assert.That(history.Revision, Is.EqualTo(3));
        Assert.That(history.TryUndo(current, out var u1), Is.True);
        Assert.That(u1, Is.EqualTo("v2"));
        Assert.That(history.TryUndo(u1, out var u2), Is.True);
        Assert.That(u2, Is.EqualTo("v1"));
        Assert.That(history.TryUndo(u2, out _), Is.False); // v0 was evicted by maxEntries: 2

        Assert.That(history.TryRedo(u2, out var r1), Is.True);
        Assert.That(r1, Is.EqualTo("v2"));
    }

    [Test]
    public async Task DelayedExecution_DisposeCancelsPendingWork()
    {
        var ran = false;
        var delayed = new DelayedExecution(TimeSpan.FromMilliseconds(150));
        delayed.Run(_ => ran = true, "test");
        delayed.Dispose();

        await Task.Delay(250);
        Assert.That(ran, Is.False);
    }
}
