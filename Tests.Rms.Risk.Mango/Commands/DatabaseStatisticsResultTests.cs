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
using Rms.Risk.Mango.Services;

namespace Tests.Rms.Risk.Mango.Commands;

[TestFixture]
internal class DatabaseStatisticsResultTests
{
    [Test]
    public void LogicalAndPhysicalSizesAreNotStackedTogether()
    {
        var result = DatabaseStatisticsResult.Parse(BsonDocument.Parse("""
            {ok:1,dataSize:500,storageSize:300,indexSize:100,freeStorageSize:60,indexFreeStorageSize:20}
            """));
        var footprint = result.Charts.Single(x => x.Title == "Overall data footprint");
        Assert.That(footprint.Stacked, Is.False);
        Assert.That(footprint.Series.Select(x => x.Values.Single()), Is.EqualTo(new double?[] { 500, 300, 100 }));
        var utilization = result.Charts.Single(x => x.Title == "Storage utilization");
        Assert.That(utilization.Stacked, Is.True);
        Assert.That(utilization.Series.Single(x => x.Label == "In use").Values, Is.EqualTo(new double?[] { 240, 80 }));
        Assert.That(utilization.Series.Single(x => x.Label == "Reusable").Values, Is.EqualTo(new double?[] { 60, 20 }));
    }

    [Test]
    public void ScaledShardSizesAreNormalizedAndTopLevelTotalsAreNotDoubleCounted()
    {
        var result = DatabaseStatisticsResult.Parse(BsonDocument.Parse("""
            {ok:1,dataSize:10,scaleFactor:1024,avgObjSize:128,raw:{
              "a/host-a":{ok:1,dataSize:3,storageSize:8,indexSize:2,objects:30},
              "b/host-b":{ok:1,dataSize:1024,storageSize:2048,indexSize:512,objects:10,scaleFactor:1}}}
            """));
        Assert.That(result.Totals["dataSize"].ToDouble(), Is.EqualTo(10240));
        Assert.That(result.Totals["storageSize"].ToDouble(), Is.EqualTo(10240));
        Assert.That(result.Totals["avgObjSize"].ToDouble(), Is.EqualTo(128), "Average object size is not scaled by MongoDB.");
        Assert.That(result.Totals["objects"].ToInt64(), Is.EqualTo(40));
        var spread = result.Charts.Single(x => x.Title == "Storage by shard");
        Assert.That(spread.Labels, Is.EqualTo(new[] { "a (80%)", "b (20%)" }));
        Assert.That(spread.Series.Single(x => x.Label == "Storage used").Values, Is.EqualTo(new double?[] { 8, 2 }));
        Assert.That(spread.Series.Single(x => x.Label == "Index used").Values, Is.EqualTo(new double?[] { 2, 0.5 }));
        Assert.That(spread.Series.Where(x => x.Label.EndsWith("free")).SelectMany(x => x.Values), Is.All.Null);
        Assert.That(spread.Unit, Is.EqualTo("KiB"));
    }

    [Test]
    public void MissingFreeSpaceIsNotPresentedAsZeroFreeOrFullyUsed()
    {
        var result = DatabaseStatisticsResult.Parse(BsonDocument.Parse("{ok:1,dataSize:500,storageSize:300,indexSize:100}"));
        var chart = result.Charts.Single(x => x.Title == "Storage utilization");
        Assert.That(chart.Series.Single(x => x.Label == "In use").Values, Is.All.Null);
        Assert.That(chart.Series.Single(x => x.Label == "Reusable").Values, Is.All.Null);
        Assert.That(chart.Series.Single(x => x.Label.StartsWith("Allocated;")).Values, Is.EqualTo(new double?[] { 300, 100 }));
        Assert.That(result.Notices, Has.Some.Contains("not treated as zero"));
        Assert.That(result.Charts.Any(x => x.Title == "Storage by shard"), Is.False);
    }

    [Test]
    public void FailedAndIncompleteShardsRemainExplicitWithoutShardOutcomeTable()
    {
        var result = CommandResultPresenter.Present("dbStats", BsonDocument.Parse("""
            {ok:1,raw:{a:{ok:1,dataSize:40,storageSize:100,indexSize:20},b:{ok:0,errmsg:"Not authorized"},
             c:{ok:1,storageSize:50}}}
            """));
        Assert.That(result.IsError, Is.True);
        Assert.That(result.Notices, Has.Some.Contains("Not authorized"));
        Assert.That(result.Notices, Has.Some.Contains("Partial shard coverage"));
        Assert.That(result.Notices, Has.Some.Contains("did not return collection and index allocations"));
        Assert.That(result.Tables.Select(x => x.Title), Does.Not.Contain("Shard outcomes"));
        Assert.That(result.Charts!.Single(x => x.Title == "Storage by shard").Labels, Is.EqualTo(new[] { "a (100%)" }));
        Assert.That(result.Facts.Any(x => x.Label == "Data size"), Is.False, "Incomplete shard fields must not produce an invented aggregate.");
    }

    [Test]
    public void ShardStacksPartitionPhysicalAllocationWithoutAddingLogicalData()
    {
        var result = DatabaseStatisticsResult.Parse(BsonDocument.Parse("""
            {ok:1,raw:{a:{ok:1,dataSize:9999,storageSize:300,indexSize:100,freeStorageSize:60,indexFreeStorageSize:20},
             b:{ok:1,storageSize:150,indexSize:50,freeStorageSize:30,indexFreeStorageSize:10}}}
            """));
        var chart = result.Charts.Single(x => x.Title == "Storage by shard");
        Assert.That(chart.Stacked, Is.True);
        Assert.That(chart.Wide, Is.True);
        Assert.That(chart.Labels, Is.EqualTo(new[] { "a (66.7%)", "b (33.3%)" }));
        Assert.That(chart.Series.Select(x => x.Label), Is.EqualTo(new[] { "Index used", "Index free", "Storage used", "Storage free" }));
        Assert.That(chart.Series.Single(x => x.Label == "Index used").Values, Is.EqualTo(new double?[] { 80, 40 }));
        Assert.That(chart.Series.Single(x => x.Label == "Index free").Values, Is.EqualTo(new double?[] { 20, 10 }));
        Assert.That(chart.Series.Single(x => x.Label == "Storage used").Values, Is.EqualTo(new double?[] { 240, 120 }));
        Assert.That(chart.Series.Single(x => x.Label == "Storage free").Values, Is.EqualTo(new double?[] { 60, 30 }));
    }

    [Test]
    public void MissingShardFreeSpaceUsesAllocationForOnlyTheUnknownComponent()
    {
        var result = DatabaseStatisticsResult.Parse(BsonDocument.Parse("""
            {ok:1,raw:{a:{ok:1,storageSize:300,indexSize:100,freeStorageSize:60},
             b:{ok:1,storageSize:60,indexSize:40,freeStorageSize:0,indexFreeStorageSize:0}}}
            """));
        var chart = result.Charts.Single(x => x.Title == "Storage by shard");
        Assert.That(chart.Series.Single(x => x.Label == "Index used").Values, Is.EqualTo(new double?[] { 100, 40 }));
        Assert.That(chart.Series.Single(x => x.Label == "Index free").Values, Is.EqualTo(new double?[] { null, 0 }));
        Assert.That(chart.Series.Single(x => x.Label == "Storage used").Values, Is.EqualTo(new double?[] { 240, 60 }));
        Assert.That(chart.Series.Single(x => x.Label == "Storage free").Values, Is.EqualTo(new double?[] { 60, 0 }));
        Assert.That(result.Notices, Has.Some.Contains("allocated size is shown in place of measured used size"));
    }

    [Test]
    public void ShardReusableSpaceIsCappedWithoutNegativeSegmentsAndZeroAllocationIsRetained()
    {
        var result = DatabaseStatisticsResult.Parse(BsonDocument.Parse("""
            {ok:1,raw:{a:{ok:1,storageSize:100,indexSize:20,freeStorageSize:150,indexFreeStorageSize:30},
             b:{ok:1,storageSize:0,indexSize:0,freeStorageSize:0,indexFreeStorageSize:0}}}
            """));
        var chart = result.Charts.Single(x => x.Title == "Storage by shard");
        Assert.That(chart.Labels, Is.EqualTo(new[] { "a (100%)", "b (0%)" }));
        Assert.That(chart.Series.Single(x => x.Label == "Index used").Values, Is.EqualTo(new double?[] { 0, 0 }));
        Assert.That(chart.Series.Single(x => x.Label == "Index free").Values, Is.EqualTo(new double?[] { 20, 0 }));
        Assert.That(chart.Series.Single(x => x.Label == "Storage used").Values, Is.EqualTo(new double?[] { 0, 0 }));
        Assert.That(chart.Series.Single(x => x.Label == "Storage free").Values, Is.EqualTo(new double?[] { 100, 0 }));
        Assert.That(result.Notices, Has.Some.Contains("exceeds allocation"));
    }

    [Test]
    public void FilesystemSpaceIsSeparateAndNotSummedAcrossShards()
    {
        var result = DatabaseStatisticsResult.Parse(BsonDocument.Parse("""
            {ok:1,fsUsedSize:60,fsTotalSize:100,raw:{a:{ok:1,fsUsedSize:60,fsTotalSize:100},b:{ok:1,fsUsedSize:60,fsTotalSize:100}}}
            """));
        var filesystem = result.Charts.Single(x => x.Title == "Filesystem utilization");
        Assert.That(filesystem.Series.Select(x => x.Values.Single()), Is.EqualTo(new double?[] { 60, 40 }));
        var rawOnly = DatabaseStatisticsResult.Parse(BsonDocument.Parse("{raw:{a:{fsUsedSize:60,fsTotalSize:100}}}"));
        Assert.That(rawOnly.Charts.Any(x => x.Title == "Filesystem utilization"), Is.False);
    }

    [Test]
    public void PartialShardFreeSpaceCannotBeCombinedWithWholeDatabaseAllocation()
    {
        var result = DatabaseStatisticsResult.Parse(BsonDocument.Parse("""
            {ok:1,storageSize:1000,raw:{a:{ok:1,storageSize:100,freeStorageSize:20},b:{ok:0,errmsg:"Unavailable"}}}
            """));
        Assert.That(result.Totals.Contains("freeStorageSize"), Is.False);
        Assert.That(result.Charts.Single(x => x.Title == "Storage utilization").Series.Single(x => x.Label.StartsWith("Allocated;")).Values,
            Is.EqualTo(new double?[] { 1000 }));
    }

    [Test]
    public void ZeroAndInvalidMeasurementsAreDistinguished()
    {
        var empty = DatabaseStatisticsResult.Parse(BsonDocument.Parse("{ok:1,dataSize:0,storageSize:0,indexSize:0,freeStorageSize:0,indexFreeStorageSize:0}"));
        Assert.That(empty.Charts.Single(x => x.Title == "Storage utilization").Series.Single(x => x.Label == "In use").Values,
            Is.EqualTo(new double?[] { 0, 0 }));
        var invalid = DatabaseStatisticsResult.Parse(BsonDocument.Parse("{ok:1,dataSize:-1,storageSize:10,scaleFactor:0}"));
        Assert.That(invalid.Charts, Is.Empty);
        Assert.That(invalid.Notices, Has.Some.Contains("valid scale factor"));
        var excess = DatabaseStatisticsResult.Parse(BsonDocument.Parse("{ok:1,storageSize:100,freeStorageSize:200}"));
        Assert.That(excess.Charts.Single(x => x.Title == "Storage utilization").Series.Single(x => x.Label == "Reusable").Values[0],
            Is.EqualTo(100));
        Assert.That(excess.Notices, Has.Some.Contains("exceeds allocation"));
        var invalidFilesystem = DatabaseStatisticsResult.Parse(BsonDocument.Parse("{ok:1,fsUsedSize:200,fsTotalSize:100}"));
        Assert.That(invalidFilesystem.Charts, Is.Empty);
        Assert.That(invalidFilesystem.Notices, Has.Some.Contains("usage exceeds capacity"));
    }

    [Test]
    public void ReusableStorageOptionIsOmittedForLegacyServersUnlessExplicitlyRequested()
    {
        var command = CommandCatalog.Guided.Single(x => x.Command == "dbStats");
        Assert.That(command.Build("db", "", new Dictionary<string, string>()).Contains("freeStorage"), Is.False);
        Assert.That(command.Build("db", "", new Dictionary<string, string> { ["freeStorage"] = "true" })["freeStorage"].AsBoolean, Is.True);
    }
}
