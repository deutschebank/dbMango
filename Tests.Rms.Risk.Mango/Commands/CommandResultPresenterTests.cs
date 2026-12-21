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
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using MongoDB.Bson;
using Moq;
using Rms.Risk.Mango.Components.Commands;
using Rms.Risk.Mango.Pivot.UI.Controls;
using Rms.Risk.Mango.Services;

namespace Tests.Rms.Risk.Mango.Commands;

[TestFixture]
internal class CommandResultPresenterTests
{
    [Test]
    public void StorageSummaryHonoursServerScaleAndPreservesLargeCounts()
    {
        var result = CommandResultPresenter.Present("collStats", BsonDocument.Parse("""
            {ok:1, ns:"db.trades", count:NumberLong("9007199254740993"), size:8192, scaleFactor:1024,
             nindexes:2, operationTime:Timestamp(1,1), wiredTiger:{internal:"Not useful in summary"}}
            """));
        Assert.That(result.Facts.Single(x => x.Label == "Documents").Value, Is.EqualTo("9,007,199,254,740,993"));
        Assert.That(result.Facts.Single(x => x.Label == "Data size").Value, Is.EqualTo("8 MiB"));
        Assert.That(result.Facts.Select(x => x.Label), Does.Not.Contain("Operation time").And.Not.Contain("Wired Tiger"));
    }

    [Test]
    public void ValidationKeepsWarningsAndInvalidIndexErrorsVisible()
    {
        var result = CommandResultPresenter.Present("validate", BsonDocument.Parse("""
            {ok:1,valid:false,nrecords:100,nInvalidDocuments:2,warnings:["Full validation was not requested"],
             errors:["Invalid BSON"],indexDetails:{desk_1:{valid:false,errors:["Missing index entry"]}}}
            """));
        Assert.That(result.IsError, Is.True);
        Assert.That(result.Outcome, Is.EqualTo("Collection validation failed."));
        Assert.That(result.Notices, Has.Some.Contains("Full validation was not requested"));
        Assert.That(result.Notices, Has.Some.Contains("Missing index entry"));
        Assert.That(result.Notices, Has.Some.Contains("Invalid BSON"));
    }

    [Test]
    public void IndexCursorIsBoundedAndNeverPresentedAsACompleteListing()
    {
        var reply = new BsonDocument
        {
            ["ok"] = 1,
            ["cursor"] = new BsonDocument
            {
                ["id"] = 123L,
                ["firstBatch"] = new BsonArray(Enumerable.Range(0, 60).Select(i =>
                    new BsonDocument { ["name"] = "index_" + i, ["key"] = new BsonDocument("Desk", 1), ["unique"] = true }))
            }
        };
        var result = CommandResultPresenter.Present("listIndexes", reply);
        var table = result.Tables.Single();
        Assert.That(table.TotalRows, Is.EqualTo(60));
        Assert.That(table.Rows, Has.Count.EqualTo(50));
        Assert.That(table.Columns, Is.EqualTo(new[] { "Name", "Keys", "Unique" }));
        Assert.That(table.Rows[0], Is.EqualTo(new[] { "index_0", "Desk: 1", "Yes" }));
        Assert.That(result.Notices, Has.Some.Contains("Partial listing"));
        Assert.That(reply["cursor"]["firstBatch"].AsBsonArray, Has.Count.EqualTo(60), "The JSON alternative must retain the complete reply.");
    }

    [Test]
    public void OlderReplicaRepliesDoNotInventMissingHealthOrUptime()
    {
        var result = CommandResultPresenter.Present("replSetGetStatus", BsonDocument.Parse("""
            {ok:1,set:"rs0",members:[{name:"a:27017",stateStr:"PRIMARY",health:1},{name:"b:27017",stateStr:"UNKNOWN"}]}
            """));
        var table = result.Tables.Single();
        Assert.That(table.Columns, Is.EqualTo(new[] { "Member", "State", "Health" }));
        Assert.That(table.Rows[0][2], Is.EqualTo("Healthy"));
        Assert.That(table.Rows[1][2], Is.EqualTo("Not returned"));
    }

    [Test]
    public void WriteConcernAndShardFailuresCannotLookSuccessful()
    {
        var concern = CommandResultPresenter.Present("createIndexes", BsonDocument.Parse("""
            {ok:1,numIndexesBefore:1,numIndexesAfter:2,writeConcernError:{code:64,errmsg:"Waiting for replication timed out"}}
            """));
        Assert.That(concern.IsError, Is.True);
        Assert.That(concern.Notices, Has.Some.Contains("Waiting for replication timed out"));
        var shard = CommandResultPresenter.Present("collMod", BsonDocument.Parse("""
            {ok:1,raw:{shardA:{ok:1},shardB:{ok:0,errmsg:"Not primary"}}}
            """));
        Assert.That(shard.IsError, Is.True);
        Assert.That(shard.Outcome, Does.Contain("failure"));
        Assert.That(shard.Tables.Single().Rows[1], Is.EqualTo(new[] { "shardB", "Failed", "Not primary" }));
    }

    [Test]
    public void LogSummaryShowsTheTailRatherThanOldestLines()
    {
        var result = CommandResultPresenter.Present("getLog", new BsonDocument
        {
            ["ok"] = 1, ["log"] = new BsonArray(Enumerable.Range(0, 80).Select(x => new BsonString("line " + x)))
        });
        var table = result.Tables.Single();
        Assert.That(table.Tail, Is.True);
        Assert.That(table.Rows[0][0], Is.EqualTo("line 30"));
        Assert.That(table.Rows[^1][0], Is.EqualTo("line 79"));
    }

    [Test]
    public async Task ResultsTabIsTheDefaultAndDoesNotDumpRawJson()
    {
        await using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<CommandResults>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Command"] = "collStats",
                ["Results"] = new[] { BsonDocument.Parse("""{ok:1,ns:"db.trades",count:12,size:1024,operationTime:Timestamp(1,1)}""") }
            }));
            return root.ToHtmlString();
        });
        Assert.That(html, Does.Contain("Results").And.Contain("JSON").And.Contain("Documents").And.Contain("1 KiB"));
        Assert.That(html, Does.Contain("aria-selected=\"true\"").And.Contain("aria-selected=\"false\""));
        Assert.That(html, Does.Not.Contain("operationTime").And.Not.Contain("<pre"));
    }

    [Test]
    public async Task ParsedRowsUseTableControlWithThePresentedColumnsAndValues()
    {
        var activator = new CapturingActivator();
        await using var services = new ServiceCollection().AddLogging()
            .AddSingleton(Mock.Of<IJSRuntime>()).AddSingleton<IComponentActivator>(activator).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<CommandResults>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Command"] = "listIndexes",
                ["Results"] = new[] { BsonDocument.Parse("""
                    {ok:1,cursor:{id:0,firstBatch:[{name:"desk_1",key:{Desk:1},unique:true},{name:"expires",key:{ExpiresAt:1},expireAfterSeconds:0}]}}
                    """) }
            }));
            var table = activator.Tables.Single();
            Assert.That(table.Items.Headers, Is.EqualTo(new[] { "Name", "Keys", "Unique", "TTL" }));
            Assert.That(table.Items.Count, Is.EqualTo(2));
            Assert.That(table.Items.Get(1, 0), Is.EqualTo("Desk: 1"));
            Assert.That(table.Items.Get(3, 1), Is.EqualTo("0 s"));
            Assert.That(root.ToHtmlString(), Does.Contain("desk_1").And.Contain("expires"));
        });
    }

    private sealed class CapturingActivator : IComponentActivator
    {
        internal List<TableControl> Tables { get; } = [];
        public IComponent CreateInstance(Type componentType)
        {
            var component = (IComponent)Activator.CreateInstance(componentType)!;
            if (component is TableControl table) Tables.Add(table);
            return component;
        }
    }
}
