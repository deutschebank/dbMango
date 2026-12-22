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
internal class CommandCatalogTests
{
    [Test]
    public void BuildsTypedPayloadsAndPreservesQuotedNames()
    {
        var command = Task("Create collection").Build("db", "", new Dictionary<string, string>
        {
            ["name"] = "quoted\"collection", ["capped"] = "false"
        });
        Assert.That(command["create"].AsString, Is.EqualTo("quoted\"collection"));
        Assert.That(command["capped"].BsonType, Is.EqualTo(BsonType.Boolean));
        Assert.That(command.Contains("size"), Is.False, "An omitted setting must not become zero.");
        Assert.That(BsonDocument.Parse(command.ToJson()), Is.EqualTo(command));
        var ping = Task("Ping").Build("empty-db", "", new Dictionary<string, string>());
        Assert.That(ping, Is.EqualTo(new BsonDocument("ping", 1)));
    }

    [Test]
    public void TimeSeriesUsesOnlySupportedSelectedOptions()
    {
        var command = Task("Create timeseries").Build("db", "", new Dictionary<string, string>
        {
            ["name"] = "metrics", ["timeField"] = "at"
        });
        Assert.That(command, Is.EqualTo(BsonDocument.Parse("""{"create":"metrics","timeseries":{"timeField":"at"}}""")));
        Assert.That(Task("Create timeseries").MinimumVersion, Is.EqualTo("5.0"));
    }

    [TestCase("Validate collection", "full", "invalid")]
    [TestCase("Distinct values", "query", "{not-json")]
    [TestCase("Create collection", "size", "-1")]
    [TestCase("Set index filter", "indexes", "{}")]
    public void InvalidInputCannotProduceAnExecutablePayload(string title, string field, string value)
    {
        var definition = Task(title);
        var values = definition.Inputs.Where(x => x.Required).ToDictionary(x => x.Key,
            x => x.Kind == CommandFieldKind.Document ? "{}" : "test");
        values[field] = value;
        Assert.Throws<FormatException>(() => definition.Build("db", "trades", values));
    }

    [Test]
    public void NamespaceCommandsUseTheDatabaseAndCollectionNotOne()
    {
        var values = new Dictionary<string, string> { ["to"] = "archive" };
        var rename = Task("Rename collection").Build("trading", "trades", values);
        Assert.That(rename["renameCollection"].AsString, Is.EqualTo("trading.trades"));
        Assert.That(rename["to"].AsString, Is.EqualTo("trading.archive"));
        var abort = Task("Abort resharding").Build("trading", "trades", new Dictionary<string, string>());
        Assert.That(abort["abortReshardCollection"].AsString, Is.EqualTo("trading.trades"));
        Assert.Throws<FormatException>(() => Task("Abort resharding").Build("trading", "", new Dictionary<string, string>()));
        foreach (var task in CommandCatalog.Guided.Where(x => CommandCatalog.NamespaceCommands.Contains(x.Command)))
        {
            var inputs = task.Inputs.ToDictionary(x => x.Key, x => x.Kind switch
            {
                CommandFieldKind.Document => "{}",
                CommandFieldKind.Array => "[{},{}]",
                CommandFieldKind.Boolean => "false",
                _ => "example"
            });
            Assert.That(task.Build("trading", "trades", inputs)[task.Command].AsString, Is.EqualTo("trading.trades"), task.Title);
        }
    }

    [Test]
    public void ParameterNameBecomesAFieldNotAnArbitraryCommand()
    {
        var command = Task("Read server parameter").Build("db", "", new Dictionary<string, string> { ["parameter"] = "quiet" });
        Assert.That(command, Is.EqualTo(BsonDocument.Parse("""{"getParameter":1,"quiet":1}""")));
        Assert.Throws<FormatException>(() => Task("Read server parameter").Build("db", "",
            new Dictionary<string, string> { ["parameter"] = "$db" }));
    }

    [Test]
    public void CappedCollectionRequiresPositiveSizeAndLinksEncodeContext()
    {
        Assert.Throws<FormatException>(() => Task("Create collection").Build("db", "",
            new Dictionary<string, string> { ["name"] = "events", ["capped"] = "true" }));
        Assert.That(CommandCatalog.Link("admin/commands", "db space", "instance", "a#b", "distinct"),
            Is.EqualTo("admin/commands/db%20space/instance/a%23b?command=distinct"));
        Assert.That(CommandCatalog.ExistingPages["aggregate"], Is.EqualTo("user/aggregate"));
        Assert.That(CommandCatalog.ExistingPages["createUser"], Is.EqualTo("admin/users"));
        Assert.That(CommandCatalog.Guided.Any(x => x.Command is "insert" or "update" or "delete" or "aggregate" or "createUser"), Is.False);
    }

    private static GuidedCommand Task(string title) => CommandCatalog.Guided.Single(x => x.Title == title);
}
