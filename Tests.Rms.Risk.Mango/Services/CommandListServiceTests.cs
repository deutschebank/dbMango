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

namespace Tests.Rms.Risk.Mango.Services;

[TestFixture]
internal class CommandListServiceTests
{
    [Test]
    public async Task GetCommands_FetchesIndependentSnapshotsForEachEndpointAndRequest()
    {
        var first = CreateAdmin(Response("find"));
        var second = CreateAdmin(Response("insert"));
        var service = new CommandListService();

        var firstSnapshot = await service.GetCommands(first.Object, default);
        var secondSnapshot = await service.GetCommands(second.Object, default);
        first.Setup(x => x.RunCommand(It.IsAny<BsonDocument>(), null, It.IsAny<CancellationToken>()))
             .ReturnsAsync(Response("update"));
        var refreshed = await service.GetCommands(first.Object, default);

        Assert.That(firstSnapshot.Select(x => x.Name), Is.EqualTo(new[] { "find" }));
        Assert.That(secondSnapshot.Select(x => x.Name), Is.EqualTo(new[] { "insert" }));
        Assert.That(refreshed.Select(x => x.Name), Is.EqualTo(new[] { "update" }));
        Assert.That(refreshed, Is.Not.SameAs(firstSnapshot));
        first.Verify(x => x.RunCommand(It.Is<BsonDocument>(d => d.Equals(new BsonDocument("listCommands", 1))), null, default), Times.Exactly(2));
        second.Verify(x => x.RunCommand(It.IsAny<BsonDocument>(), null, default), Times.Once);
    }

    [Test]
    public async Task GetCommands_ReturnsSnapshotThatCannotBeMutated()
    {
        var response = Response("find");
        var service = new CommandListService();
        var result = await service.GetCommands(CreateAdmin(response).Object, default);
        var collection = (ICollection<CommandDef>)result;
        var list = (IList<CommandDef>)result;

        Assert.That(collection.IsReadOnly, Is.True);
        Assert.Throws<NotSupportedException>(() => collection.Clear());
        Assert.Throws<NotSupportedException>(() => collection.Add(result.Single()));
        Assert.Throws<NotSupportedException>(() => list[0] = result.Single() with { Name = "changed" });
        response["commands"].AsBsonDocument.Clear();
        Assert.That(result.Single().Name, Is.EqualTo("find"));
    }

    [Test]
    public async Task GetCommands_EncodesServerHelpBeforeFormattingAllLineEndings()
    {
        var response = Response("find", new BsonDocument
        {
            { "help", "<script>alert(\"x\")</script>&\r\nnext\nlast\rend" },
            { "adminOnly", false }
        });

        var result = await new CommandListService().GetCommands(CreateAdmin(response).Object, default);

        Assert.That(result.Single().Description.Value,
            Is.EqualTo("&lt;script&gt;alert(&quot;x&quot;)&lt;/script&gt;&amp;<br/>next<br/>last<br/>end"));
        Assert.That(result.Single().AdminOnly, Is.False);
    }

    [Test]
    public async Task GetCommands_UsesEmptyHelpAndConservativeAdminOnlyWhenOptionalFieldsAreAbsent()
    {
        var result = await new CommandListService().GetCommands(CreateAdmin(Response("unknown")).Object, default);

        Assert.That(result.Single().Description.Value, Is.Empty);
        Assert.That(result.Single().AdminOnly, Is.True);
    }

    [Test]
    public async Task GetCommands_PropagatesFailureAndRetriesOnNextCall()
    {
        var failure = new InvalidOperationException("Endpoint is unavailable.");
        var admin = new Mock<IMongoDbDatabaseAdminService>(MockBehavior.Strict);
        admin.SetupSequence(x => x.RunCommand(It.IsAny<BsonDocument>(), null, It.IsAny<CancellationToken>()))
             .ThrowsAsync(failure)
             .ReturnsAsync(Response("find"));
        var service = new CommandListService();

        Assert.That(await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await service.GetCommands(admin.Object, default)), Is.SameAs(failure));
        Assert.That((await service.GetCommands(admin.Object, default)).Single().Name, Is.EqualTo("find"));
    }

    [Test]
    public async Task GetCommands_DoesNotCallEndpointWhenAlreadyCancelled()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var admin = new Mock<IMongoDbDatabaseAdminService>(MockBehavior.Strict);

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await new CommandListService().GetCommands(admin.Object, cancellation.Token));
        admin.VerifyNoOtherCalls();
    }

    [Test]
    public async Task GetCommands_PassesCancellationToEndpointAndDoesNotCacheCancelledRequests()
    {
        using var cancellation = new CancellationTokenSource();
        var admin = new Mock<IMongoDbDatabaseAdminService>(MockBehavior.Strict);
        admin.Setup(x => x.RunCommand(It.IsAny<BsonDocument>(), null, cancellation.Token))
             .Callback(() => cancellation.Cancel())
             .Returns(() => Task.FromCanceled<BsonDocument>(cancellation.Token));
        var service = new CommandListService();

        await Assert.CatchAsync<OperationCanceledException>(
            async () => await service.GetCommands(admin.Object, cancellation.Token));
        admin.Verify(x => x.RunCommand(It.IsAny<BsonDocument>(), null, cancellation.Token), Times.Once);
        admin.Setup(x => x.RunCommand(It.IsAny<BsonDocument>(), null, CancellationToken.None))
             .ReturnsAsync(Response("find"));
        Assert.That((await service.GetCommands(admin.Object, CancellationToken.None)).Single().Name, Is.EqualTo("find"));
    }

    [Test]
    public async Task GetCommands_HonorsCancellationEvenIfEndpointReturnsSuccessfully()
    {
        using var cancellation = new CancellationTokenSource();
        var admin = CreateAdmin(Response("find"));
        admin.Setup(x => x.RunCommand(It.IsAny<BsonDocument>(), null, cancellation.Token))
             .Callback(() => cancellation.Cancel())
             .ReturnsAsync(Response("find"));

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await new CommandListService().GetCommands(admin.Object, cancellation.Token));
    }

    [TestCaseSource(nameof(MalformedResponses))]
    public async Task GetCommands_RejectsMalformedResponsesWithoutPoisoningNextRequest(BsonDocument response, string field)
    {
        var admin = new Mock<IMongoDbDatabaseAdminService>(MockBehavior.Strict);
        admin.SetupSequence(x => x.RunCommand(It.IsAny<BsonDocument>(), null, It.IsAny<CancellationToken>()))
             .ReturnsAsync(response)
             .ReturnsAsync(Response("find"));
        var service = new CommandListService();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await service.GetCommands(admin.Object, default));

        Assert.That(error!.Message, Does.Contain("listCommands").And.Contain(field));
        Assert.That((await service.GetCommands(admin.Object, default)).Single().Name, Is.EqualTo("find"));
    }

    private static IEnumerable<TestCaseData> MalformedResponses()
    {
        yield return new TestCaseData(null, "commands").SetName("NullResponse");
        yield return new TestCaseData(new BsonDocument("ok", 1), "commands").SetName("MissingCommands");
        yield return new TestCaseData(new BsonDocument("commands", BsonNull.Value), "commands").SetName("NullCommands");
        yield return new TestCaseData(new BsonDocument("commands", new BsonArray()), "commands").SetName("CommandsIsNotDocument");
        yield return new TestCaseData(new BsonDocument("commands", new BsonDocument("find", "invalid")), "commands.find").SetName("InvalidCommandMetadata");
        yield return new TestCaseData(Response(" ", new BsonDocument()), "commands. ").SetName("BlankCommandName");
        yield return new TestCaseData(Response("find", new BsonDocument("help", 1)), "commands.find.help").SetName("InvalidHelpType");
        yield return new TestCaseData(Response("find", new BsonDocument("adminOnly", "false")), "commands.find.adminOnly").SetName("InvalidAdminOnlyType");
        yield return new TestCaseData(Response("find", new BsonDocument("adminOnly", BsonNull.Value)), "commands.find.adminOnly").SetName("NullAdminOnly");
    }

    private static Mock<IMongoDbDatabaseAdminService> CreateAdmin(BsonDocument response)
    {
        var admin = new Mock<IMongoDbDatabaseAdminService>(MockBehavior.Strict);
        admin.Setup(x => x.RunCommand(It.IsAny<BsonDocument>(), null, It.IsAny<CancellationToken>()))
             .ReturnsAsync(response);
        return admin;
    }

    private static BsonDocument Response(string name, BsonDocument? metadata = null) =>
        new("commands", new BsonDocument(name, metadata ?? new BsonDocument()));
}
