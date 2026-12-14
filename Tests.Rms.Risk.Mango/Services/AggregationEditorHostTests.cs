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
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Authorization;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using Moq;
using Rms.Risk.Mango.Interfaces;
using Rms.Risk.Mango.Pivot.Core;
using Rms.Risk.Mango.Pivot.Core.Models;
using Rms.Risk.Mango.Pivot.Core.MongoDb;
using Rms.Risk.Mango.Pivot.UI.AggregationEditor;

namespace Tests.Rms.Risk.Mango.Services;

[TestFixture]
internal class AggregationEditorHostTests
{
    [Test]
    public async Task PreviewAppendsOutputCapAndUsesCapturedSourceWithoutChangingSession()
    {
        var (session, service, auth) = Setup();
        string? executed = null;
        service.Setup(s => s.AggregatePreviewAsync(It.IsAny<string>(), It.IsAny<AggregationReadOptions>(), It.IsAny<CancellationToken>()))
            .Callback<string, AggregationReadOptions, CancellationToken>((json, options, _) =>
            {
                executed = json;
                Assert.That(options.DocumentLimit, Is.EqualTo(4));
            }).Returns((string _, AggregationReadOptions _, CancellationToken token) => Documents(4, token));
        var context = AggregationEditorHost.Create(session.Object, auth, "trades");
        var state = AggregationDocument.Read("""
            [{"$group":{
              // preserve this in the template, not in BSON execution input
              "_id":"$Desk","Total":{"$sum":"$amount"}
            }}]
            """, AggregationSyntax.Json, "trades");
        var result = await context.Preview!(state, state.Stages[0].Id, 3, CancellationToken.None);
        Assert.That(result.Documents, Has.Count.EqualTo(3));
        Assert.That(result.HasMore, Is.True);
        var pipeline = BsonSerializer.Deserialize<BsonArray>(executed);
        Assert.That(executed, Does.Not.Contain("//"));
        Assert.That(pipeline[0].AsBsonDocument.Contains("$group"), Is.True);
        Assert.That(pipeline[1]["$limit"].AsInt32, Is.EqualTo(4));
        session.VerifySet(s => s.Collection = It.IsAny<string>(), Times.Never);
        session.Verify(s => s.GetCustomMongoDbService("db", "instance", "trades"), Times.Once);
    }

    [Test]
    public void WritesStreamsAndUnknownTokensNeverReachTheExecutor()
    {
        var (session, service, auth) = Setup();
        var context = AggregationEditorHost.Create(session.Object, auth, "trades");
        foreach (var json in new[] { """[{"$out":"target"}]""", """[{"$changeStream":{}}]""", """[{"$match":{[UNKNOWN]}}]""" })
        {
            var state = AggregationDocument.Read(json, AggregationSyntax.Json, "trades");
            Assert.That(async () => await context.Preview!(state, state.Stages[0].Id, 3, CancellationToken.None), Throws.Exception);
        }
        service.Verify(s => s.AggregatePreviewAsync(It.IsAny<string>(), It.IsAny<AggregationReadOptions>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task PivotPreviewUsesProviderPreprocessingWithoutResolvingSavedTemplate()
    {
        var (session, service, auth) = Setup();
        var provider = new Mock<IPivotTableDataSource>();
        var pivot = new PivotDefinition { PivotType = PivotTypeEnum.CustomQuery, KeyFields = ["Desk"], CustomQuery = """[{"$group":{"_id":{[KEYS]}}}]""" };
        provider.Setup(p => p.GetQueryTextAsync("Forge: trades", It.IsAny<PivotDefinition>(), null, It.IsAny<CancellationToken>()))
            .Returns((string _, PivotDefinition definition, FilterExpressionTree.ExpressionGroup? _, CancellationToken _) =>
            {
                Assert.That(definition.CustomQuery, Does.Contain("[KEYS]"));
                return Task.FromResult("""[{"$group":{"_id":{"physicalDesk":"$physicalDesk"}}}]""");
            });
        session.SetupGet(s => s.PivotDataSource).Returns(provider.Object);
        service.Setup(s => s.AggregatePreviewAsync(It.IsAny<string>(), It.IsAny<AggregationReadOptions>(), It.IsAny<CancellationToken>()))
            .Returns((string _, AggregationReadOptions _, CancellationToken token) => Documents(1, token));
        var context = AggregationEditorHost.Create(session.Object, auth, "Forge: trades", pivot);
        var state = AggregationDocument.Read(pivot.CustomQuery, AggregationSyntax.Json, "trades");
        await context.Preview!(state, state.Stages[0].Id, 3, CancellationToken.None);
        provider.Verify(p => p.GetQueryTextAsync("Forge: trades", It.IsAny<PivotDefinition>(), null, It.IsAny<CancellationToken>()), Times.Once);
        Assert.That(pivot.CustomQuery, Does.Contain("[KEYS]"));
    }

    [Test]
    public async Task DeniedAuthorizationIsAnErrorRatherThanEmptyResults()
    {
        var (session, service, auth) = Setup();
        session.Setup(s => s.CanAccess(auth, It.IsAny<string>(), "db")).ReturnsAsync(false);
        var context = AggregationEditorHost.Create(session.Object, auth, "trades");
        var state = AggregationDocument.Read("""[{"$limit":1}]""", AggregationSyntax.Json, "trades");
        Assert.That(async () => await context.Preview!(state, state.Stages[0].Id, 3, CancellationToken.None), Throws.TypeOf<UnauthorizedAccessException>());
        await Task.CompletedTask;
        service.Verify(s => s.AggregatePreviewAsync(It.IsAny<string>(), It.IsAny<AggregationReadOptions>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task DisabledUnresolvedStagesDoNotBlockAnUnaffectedPrefix()
    {
        var (session, service, auth) = Setup();
        service.Setup(s => s.AggregatePreviewAsync(It.IsAny<string>(), It.IsAny<AggregationReadOptions>(), It.IsAny<CancellationToken>()))
            .Returns((string _, AggregationReadOptions _, CancellationToken token) => Documents(1, token));
        var state = AggregationDocument.Read("""[{"$match":{[UNKNOWN]}},{"$limit":1}]""", AggregationSyntax.Json, "trades");
        state.Stages[0].Enabled = false;
        var context = AggregationEditorHost.Create(session.Object, auth, "trades");
        var result = await context.Preview!(state, state.Stages[1].Id, 3, CancellationToken.None);
        Assert.That(result.Documents, Has.Count.EqualTo(1));
    }

    [Test]
    public void IdentityChangesWithFilterValuesAndUnambiguousKeyLists()
    {
        var (session, _, auth) = Setup();
        var field = new FilterExpressionTree.FieldExpression { Field = "Desk", Argument = "FX" };
        var filter = new FilterExpressionTree.ExpressionGroup { Children = [field] };
        var pivot = new PivotDefinition { KeyFields = ["a,b"] };
        var first = AggregationEditorHost.Create(session.Object, auth, "Forge: trades", pivot, filter);
        field.Argument = "Rates";
        var second = AggregationEditorHost.Create(session.Object, auth, "Forge: trades", pivot, filter);
        Assert.That(second.Identity, Is.Not.EqualTo(first.Identity));
        pivot.KeyFields = ["a", "b"];
        var third = AggregationEditorHost.Create(session.Object, auth, "Forge: trades", pivot, filter);
        Assert.That(third.Identity, Is.Not.EqualTo(second.Identity));
    }

    [Test]
    public async Task DiscoveryIsBoundedAndDoesNotMutateTheSessionCollection()
    {
        var (session, service, auth) = Setup();
        service.Setup(s => s.AggregatePreviewAsync(It.IsAny<string>(), It.IsAny<AggregationReadOptions>(), It.IsAny<CancellationToken>()))
            .Callback<string, AggregationReadOptions, CancellationToken>((json, options, _) =>
            {
                Assert.That(json, Is.EqualTo("[{\"$limit\":50}]"));
                Assert.That(options.DocumentLimit, Is.EqualTo(50));
            }).Returns((string _, AggregationReadOptions _, CancellationToken token) => Documents(100, token));
        var context = AggregationEditorHost.Create(session.Object, auth, "trades");
        Assert.That((await context.DiscoverFields!(CancellationToken.None)).Select(f => f.Path), Does.Contain("Total"));
        session.VerifySet(s => s.Collection = It.IsAny<string>(), Times.Never);
    }

    private static (Mock<IUserSession>, Mock<IMongoDbService<BsonDocument>>, IAuthorizationService) Setup()
    {
        var auth = Mock.Of<IAuthorizationService>();
        var service = new Mock<IMongoDbService<BsonDocument>>();
        var session = new Mock<IUserSession>();
        session.SetupGet(s => s.Database).Returns("db");
        session.SetupGet(s => s.DatabaseInstance).Returns("instance");
        session.Setup(s => s.CanAccess(auth, It.IsAny<string>(), "db")).ReturnsAsync(true);
        session.Setup(s => s.GetCustomMongoDbService("db", "instance", "trades")).Returns(service.Object);
        return (session, service, auth);
    }
    private static async IAsyncEnumerable<BsonDocument> Documents(int count, [EnumeratorCancellation] CancellationToken token)
    {
        await Task.Yield();
        for (var i = 0; i < count; i++) { token.ThrowIfCancellationRequested(); yield return new BsonDocument("Total", i); }
    }
}
