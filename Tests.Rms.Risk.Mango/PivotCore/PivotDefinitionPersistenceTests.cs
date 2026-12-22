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
using MongoDB.Bson.Serialization;
using Newtonsoft.Json;
using Rms.Risk.Mango.Pivot.Core;

namespace Tests.Rms.Risk.Mango.PivotCore;

[TestFixture]
internal class PivotDefinitionPersistenceTests
{
    [Test]
    public void GroupingOptionsDefaultToDisabledAndRoundTripIndependentlyOfQuery()
    {
        var legacyJson = JsonConvert.DeserializeObject<PivotDefinition>("{\"Name\":\"Legacy\"}")!;
        var legacyBson = BsonSerializer.Deserialize<PivotDefinition>(new BsonDocument("Name", "Legacy"));
        Assert.That(legacyJson.EnableGrouping || legacyBson.EnableGrouping, Is.False);
        Assert.That(legacyJson.GroupingFields, Is.Empty);
        Assert.That(legacyBson.GroupingFields, Is.Empty);

        var definition = new PivotDefinition { KeyFields = ["Region", "Desk"], DataFields = ["Amount"] };
        var query = definition.ToJson(null, [], _ => "$sum");
        definition.EnableGrouping = true;
        definition.GroupingFields = ["Desk", "Region"];
        var fromJson = JsonConvert.DeserializeObject<PivotDefinition>(JsonConvert.SerializeObject(definition))!;
        var fromBson = BsonSerializer.Deserialize<PivotDefinition>(definition.ToBsonDocument());
        var clone = definition.Clone();
        foreach (var copy in new[] { fromJson, fromBson, clone })
        {
            Assert.That(copy.EnableGrouping, Is.True);
            Assert.That(copy.GroupingFields, Is.EqualTo(new[] { "Desk", "Region" }));
            Assert.That(copy.GroupingFields, Is.Not.SameAs(definition.GroupingFields));
            Assert.That(copy.ToJson(null, [], _ => "$sum"), Is.EqualTo(query));
        }
        clone.GroupingFields.Clear();
        Assert.That(definition.GroupingFields, Has.Count.EqualTo(2));
    }

    [Test]
    public void LegacyDefinitionHasNoModificationDate()
    {
        Assert.That(JsonConvert.DeserializeObject<PivotDefinition>("{\"Name\":\"Legacy\"}")!.LastModified, Is.Null);
        Assert.That(BsonSerializer.Deserialize<PivotDefinition>(new BsonDocument("Name", "Legacy")).LastModified, Is.Null);
    }

    [Test]
    public void UtcTimestampRoundTripsThroughJsonBsonAndClone()
    {
        var date = new DateTime(2026, 10, 26, 12, 30, 0, 123, DateTimeKind.Utc);
        var definition = new PivotDefinition { Name = "Test", LastModified = date };
        var json = JsonConvert.SerializeObject(definition);
        Assert.That(json, Does.Contain("2026-10-26T12:30:00.123Z"));
        Assert.That(JsonConvert.DeserializeObject<PivotDefinition>(json)!.LastModified, Is.EqualTo(date));
        var fromBson = BsonSerializer.Deserialize<PivotDefinition>(definition.ToBsonDocument());
        Assert.That(fromBson.LastModified, Is.EqualTo(date));
        Assert.That(fromBson.LastModified!.Value.Kind, Is.EqualTo(DateTimeKind.Utc));
        Assert.That(definition.Clone().LastModified, Is.EqualTo(date));
    }

    [Test]
    public void SavingSharedPivotsSortsByNameNotGroupAndStampsOnlySavedItems()
    {
        var old = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var now = old.AddYears(6);
        var unchanged = new PivotDefinition { Name = "z", Group = "A", LastModified = old };
        var document = new PivotDefinitions
        {
            Pivots = [unchanged, new() { Name = "b", Group = "A" }, new() { Name = "a", Group = "Z" }]
        };
        var saved = new PivotDefinition { Name = "b", Group = "A" };
        document.UpdatePivots([saved, new() { Name = "A", Group = "Z" }], "editor", now, true);
        Assert.That(document.Pivots.Select(x => x.Name), Is.EqualTo(new[] { "A", "a", "b", "z" }));
        Assert.That(saved.LastModified, Is.EqualTo(now));
        Assert.That(saved.Owner, Is.EqualTo("editor"));
        Assert.That(unchanged.LastModified, Is.EqualTo(old));
        Assert.That(document.Pivots.Single(x => x.Name == "a").LastModified, Is.Null);
    }

    [Test]
    public void PrivateSavesStampButRetainOrderAndExistingGroupNameIdentity()
    {
        var now = DateTime.UtcNow;
        var document = new PivotDefinitions { Pivots = [new() { Name = "z" }, new() { Name = "a" }] };
        var saved = new PivotDefinition { Name = "z", Group = "Other" };
        document.UpdatePivots([saved], "user", now, false);
        Assert.That(document.Pivots.Select(x => x.Name), Is.EqualTo(new[] { "z", "a", "z" }));
        Assert.That(saved.LastModified, Is.EqualTo(now));
    }

    [Test]
    public void SavingRejectsNonUtcTimestamp()
    {
        Assert.Throws<ArgumentException>(() => new PivotDefinitions().UpdatePivots([], "user", DateTime.Now, true));
    }
}
