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
using MongoDB.Driver;
using Moq;
using Rms.Risk.Mango.Pivot.Core;
using Rms.Risk.Mango.Pivot.Core.Models;
using Rms.Risk.Mango.Pivot.Core.MongoDb;

namespace Tests.Rms.Risk.Mango.PivotCore;

[TestFixture]
internal class AggregationReadTests
{
    [Test]
    public void InvalidAfhQueryReportsTheGenerationErrorInsteadOfReturningEmptyJson()
    {
        var source = new MongoDbDataSource(
            new MongoDbConfigRecord { MongoDbUrl = "mongodb://localhost", MongoDbDatabase = "test" }, new(), null);
        var pivot = new PivotDefinition
        {
            PivotType = PivotTypeEnum.AggregationForHumans,
            CustomQuery = """FROM "trades" PIPELINE { WHERE [UNKNOWN] }"""
        };
        Assert.That(async () => await source.GetQueryTextAsync("trades", pivot, null),
            Throws.InvalidOperationException.With.Message.Contains("Unsupported Pivot parameter: [UNKNOWN]"));
    }

    [Test]
    public async Task PreviewStopsWithinBatchAndDisposesCursorWithServerTimeout()
    {
        var cursor = new Mock<IAsyncCursor<BsonDocument>>();
        cursor.SetupSequence(c => c.MoveNextAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true).ReturnsAsync(true).ReturnsAsync(false);
        cursor.SetupGet(c => c.Current).Returns(Enumerable.Range(0, 10).Select(i => new BsonDocument("n", i)).ToArray());
        var collection = new Mock<IMongoCollection<BsonDocument>>();
        AggregateOptions? options = null;
        collection.Setup(c => c.AggregateAsync(It.IsAny<PipelineDefinition<BsonDocument, BsonDocument>>(), It.IsAny<AggregateOptions>(), It.IsAny<CancellationToken>()))
            .Callback<PipelineDefinition<BsonDocument, BsonDocument>, AggregateOptions, CancellationToken>((_, o, _) => options = o)
            .ReturnsAsync(cursor.Object);
        var service = new TestService(collection.Object);
        var documents = new List<BsonDocument>();
        await foreach (var doc in service.AggregatePreviewAsync("[]", new(4, TimeSpan.FromSeconds(2)))) documents.Add(doc);
        Assert.That(documents, Has.Count.EqualTo(4));
        Assert.That(options!.MaxTime, Is.EqualTo(TimeSpan.FromSeconds(2)));
        Assert.That(options.BatchSize, Is.EqualTo(4));
        cursor.Verify(c => c.MoveNextAsync(It.IsAny<CancellationToken>()), Times.Once);
        cursor.Verify(c => c.Dispose(), Times.Once);
    }

    [Test]
    public async Task ExistingRawReadCountsDocumentsAcrossBatches()
    {
        var cursor = new Mock<IAsyncCursor<BsonDocument>>();
        cursor.SetupSequence(c => c.MoveNextAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true).ReturnsAsync(true).ReturnsAsync(true);
        cursor.SetupGet(c => c.Current).Returns(new[] { new BsonDocument("n", 1), new BsonDocument("n", 2) });
        var collection = new Mock<IMongoCollection<BsonDocument>>();
        collection.Setup(c => c.AggregateAsync(It.IsAny<PipelineDefinition<BsonDocument, BsonDocument>>(), It.IsAny<AggregateOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync(cursor.Object);
        var count = 0;
        await foreach (var _ in new TestService(collection.Object).AggregateAsyncRaw("[]", 3)) count++;
        Assert.That(count, Is.EqualTo(3));
        cursor.Verify(c => c.MoveNextAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
        cursor.Verify(c => c.Dispose(), Times.Once);
    }

    private sealed class TestService(IMongoCollection<BsonDocument> collection) : MongoDbServiceBase<BsonDocument>(collection, new())
    {
        protected override int ProcessDuplicates(HashSet<string> duplicateIds, List<BsonDocument> dataList) => throw new NotSupportedException();
    }
}
