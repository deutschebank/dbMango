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
using MongoDB.Bson;
using Rms.Risk.Mango.Pivot.UI.SchemaEditor;

namespace Tests.Rms.Risk.Mango;

[TestFixture]
internal class SchemaDiscoveryTests
{
    [Test]
    public async Task InferencePreservesBsonTypesAndUsesEligibleParentDenominators()
    {
        var profile = new SchemaDiscovery(enumLimit: 0);
        await profile.Run(Documents(
            BsonDocument.Parse("""{"amount":{"$numberDecimal":"1.01"},"child":{"x":null},"arr":[]}"""),
            BsonDocument.Parse("""{"amount":{"$numberLong":"9007199254740993"},"child":{"x":{"$date":{"$numberLong":"0"}}},"arr":[{"x":1},{"x":2}]}"""),
            BsonDocument.Parse("""{"child":null,"arr":[null,{"y":true}]}""")),
            null, CancellationToken.None);
        var child = profile.Root.Properties["child"];
        Assert.That(child.Present, Is.EqualTo(3));
        Assert.That(child.Objects, Is.EqualTo(2));
        Assert.That(child.Properties["x"].Present, Is.EqualTo(2));
        var items = profile.Root.Properties["arr"].Items!;
        Assert.That(items.Present, Is.EqualTo(4));
        Assert.That(items.Objects, Is.EqualTo(3));
        Assert.That(items.Properties["x"].Present, Is.EqualTo(2));
        Assert.That(profile.Root.Properties["arr"].EmptyArrays, Is.EqualTo(1));
        var proposal = profile.Propose();
        Assert.That(proposal["properties"]["amount"]["bsonType"].AsBsonArray, Is.EquivalentTo(new BsonArray { "decimal", "long" }));
        Assert.That(proposal["properties"]["child"]["properties"]["x"]["bsonType"].AsBsonArray, Is.EquivalentTo(new BsonArray { "null", "date" }));
        Assert.That(proposal.Contains("required"), Is.False);
        Assert.That(proposal["properties"]["amount"].AsBsonDocument.Contains("enum"), Is.False);
        Assert.That(profile.Root.Properties["amount"].Values, Is.Empty);
        Assert.That(profile.Complete, Is.True);
    }

    [Test]
    public async Task EmptyCollectionsAndArraysDoNotInventItemTypesOrRequiredness()
    {
        var empty = new SchemaDiscovery();
        await empty.Run(Documents(), null, CancellationToken.None);
        Assert.That(empty.Propose().ElementCount, Is.Zero);
        var arrays = new SchemaDiscovery();
        await arrays.Run(Documents(new BsonDocument("items", new BsonArray())), null, CancellationToken.None);
        Assert.That(arrays.Propose()["properties"]["items"], Is.EqualTo(new BsonDocument("bsonType", "array")));
    }

    [Test]
    public async Task FullScanReplacesRatherThanDoubleCountsSampleAndNeverChangesAuthoredSchema()
    {
        var authored = new SchemaEditorSession();
        authored.Replace(BsonDocument.Parse("""{"properties":{"x":{"bsonType":"long","minimum":5}}}"""));
        var original = authored.Snapshot;
        var sample = new SchemaDiscovery();
        await sample.Run(Documents(new BsonDocument("x", 1L)), null, CancellationToken.None);
        var full = new SchemaDiscovery();
        await full.Run(Documents(new BsonDocument("x", 1L), new BsonDocument("x", "different")), null, CancellationToken.None);
        Assert.That(full.Documents, Is.EqualTo(2));
        Assert.That(full.Root.Properties["x"].Present, Is.EqualTo(2));
        Assert.That(authored.Snapshot, Is.EqualTo(original));
    }

    [Test]
    public async Task BudgetsAndCancellationCannotClaimCompleteCoverage()
    {
        var bounded = new SchemaDiscovery(maxNodes: 2);
        await bounded.Run(Documents(BsonDocument.Parse("""{"a":1,"b":2}""")), null, CancellationToken.None);
        Assert.That(bounded.TruncatedPaths, Does.Contain("/b"));
        Assert.That(bounded.Status, Does.Contain("truncated"));
        var limited = new SchemaDiscovery();
        await limited.Run(Documents(new(), new()), null, CancellationToken.None, maxDocuments: 1);
        Assert.That(limited.Documents, Is.EqualTo(1));
        Assert.That(limited.Complete, Is.False);
        Assert.That(limited.Status, Does.Contain("partial"));
        var bytes = new SchemaDiscovery();
        await bytes.Run(Documents(new BsonDocument("text", "large")), null, CancellationToken.None, maxBytes: 1);
        Assert.That(bytes.Complete, Is.False);
        Assert.That(bytes.Documents, Is.Zero);
        using var cts = new CancellationTokenSource();
        var cancelled = new SchemaDiscovery();
        cts.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => cancelled.Run(Documents(new BsonDocument()), null, cts.Token));
        Assert.That(cancelled.Complete, Is.False);
        Assert.That(cancelled.Status, Does.Contain("partial"));
    }

    [TestCase(99, true)]
    [TestCase(100, false)]
    public async Task DiscoverySupportsDepthOneHundredAndHonorsTheSelectedBudget(int depth, bool truncated)
    {
        var document = new BsonDocument("value", 1);
        for (var level = 1; level < 100; level++)
        {
            document = new BsonDocument("child", document);
        }

        var profile = new SchemaDiscovery(maxDepth: depth, enumLimit: 0);
        await profile.Run(Documents(document), null, CancellationToken.None);
        Assert.That(profile.TruncatedPaths.Count > 0, Is.EqualTo(truncated));
        if (!truncated)
        {
            var node = profile.Root;
            for (var level = 1; level < 100; level++)
            {
                node = node.Properties["child"];
            }

            Assert.That(node.Properties["value"].Present, Is.EqualTo(1));
        }
    }

    [Test]
    public async Task DiscoverySupportsFiftyThousandNodesAndTruncatesTheNextPath()
    {
        var document = new BsonDocument();
        for (var index = 0; index < 50_000; index++)
        {
            document.Add($"field{index}", 1);
        }

        var profile = new SchemaDiscovery(maxNodes: 50_000, enumLimit: 0);
        await profile.Run(Documents(document), null, CancellationToken.None);
        Assert.That(profile.Root.Properties.Count, Is.EqualTo(49_999));
        Assert.That(profile.TruncatedPaths, Is.EquivalentTo(new[] { "/field49999" }));
    }

    [Test]
    public async Task CursorFailureRetainsExplicitPartialResultsAndDoesNotRestart()
    {
        var profile = new SchemaDiscovery();
        await Assert.ThrowsAsync<IOException>(() => profile.Run(FailingDocuments(), null, CancellationToken.None));
        Assert.That(profile.Documents, Is.EqualTo(1));
        Assert.That(profile.Status, Does.Contain("Failed"));
        Assert.That(profile.Complete, Is.False);
    }

    [Test]
    public async Task EnumEvidenceIsBoundedAndNeverBecomesAnAutomaticRule()
    {
        var profile = new SchemaDiscovery(enumLimit: 2);
        await profile.Run(Documents(new BsonDocument("x", 1), new BsonDocument("x", 2), new BsonDocument("x", 3)), null, CancellationToken.None);
        Assert.That(profile.Root.Properties["x"].EnumOverflow, Is.True);
        Assert.That(profile.Root.Properties["x"].Values, Is.Empty);
        Assert.That(profile.Propose()["properties"]["x"].AsBsonDocument.Contains("enum"), Is.False);
    }

    [Test]
    public void ValidationUsesOneFacetAndCapsIdentityResultsWithoutExposingDocuments()
    {
        var schema = BsonDocument.Parse("""{"properties":{"amount":{"bsonType":"decimal"}}}""");
        var pipeline = MongoDB.Bson.Serialization.BsonSerializer.Deserialize<BsonArray>(
            SchemaValidation.Pipeline(schema, new BsonDocument("book", "A"), 123));
        Assert.That(pipeline[0]["$match"], Is.EqualTo(new BsonDocument("book", "A")));
        Assert.That(pipeline[1]["$sample"]["size"].AsInt32, Is.EqualTo(123));
        var branches = pipeline[2]["$facet"].AsBsonDocument;
        Assert.That(branches["identities"][1]["$limit"].AsInt32, Is.EqualTo(20));
        Assert.That(branches["identities"][2]["$project"], Is.EqualTo(new BsonDocument("_id", 1)));
        Assert.That(branches.Values.SelectMany(x => x.AsBsonArray).Any(x => x.AsBsonDocument.Contains("$facet")), Is.False);
        Assert.That(branches["invalid"][0]["$match"]["$nor"][0]["$jsonSchema"], Is.EqualTo(schema));
        Assert.Throws<FormatException>(() => SchemaValidation.Pipeline(new BsonDocument("$ref", "#"), new(), null));
    }

    [Test]
    public void MetadataUpdateUsesExpectedRevisionAndDoesNotOverwriteLegacySchema()
    {
        var command = SchemaProjectStore.SaveCommand("Trades", new BsonDocument("bsonType", "object"), "old", "next", DateTime.UtcNow);
        Assert.That(command["update"].AsString, Is.EqualTo("Trades-Meta"));
        Assert.That(command["updates"][0]["q"]["_id"].AsString, Is.EqualTo("VisualSchema"));
        Assert.That(command["updates"][0]["q"]["Revision"].AsString, Is.EqualTo("old"));
        Assert.That(command["updates"][0]["u"]["$set"]["Revision"].AsString, Is.EqualTo("next"));
        Assert.Throws<InvalidOperationException>(() => SchemaProjectStore.CheckSaved(BsonDocument.Parse("""{"ok":1,"n":0}""")));
        Assert.Throws<InvalidOperationException>(() => SchemaProjectStore.CheckSaved(BsonDocument.Parse("""{"ok":1,"n":1,"writeErrors":[{"code":11000}]}""")));
        Assert.DoesNotThrow(() => SchemaProjectStore.CheckSaved(BsonDocument.Parse("""{"ok":1,"n":1}""")));
    }

    [Test]
    public async Task AnyTagPoolsSiblingValuesButKeepsFixedDescendantsAndTheirOptionality()
    {
        var profile = new SchemaDiscovery(enumLimit: 0);
        await profile.Run(Documents(
            BsonDocument.Parse("""{"RhoDetails":{"OpeningRho":{"XAU_LIBOR":{"Ccy":"XAU","CurveType":"LIBOR","Data":{"ON":1.0,"TN":2.0}},"EUR_LIBOR":{"Ccy":"EUR","CurveType":"LIBOR","CurveName":"euro","Data":{"ON":3.0}}}}}"""),
            BsonDocument.Parse("""{"RhoDetails":{"OpeningRho":{"GBP_SONIA":{"Ccy":"GBP","CurveType":"SONIA","Data":{"TN":4.0}}}}}""")),
            null, CancellationToken.None);
        const string map = "/properties/RhoDetails/properties/OpeningRho";
        var review = new SchemaDiscoveryReviewModel(profile.Root).WithMaps([map]);
        var schema = review.ApplyMaps(new BsonDocument(), [map]);
        var node = schema["properties"]["RhoDetails"]["properties"]["OpeningRho"].AsBsonDocument;
        Assert.That(node.Contains("properties"), Is.False);
        var shape = node["additionalProperties"]["properties"].AsBsonDocument;
        Assert.That(shape.Names, Is.EquivalentTo(new[] { "Ccy", "CurveType", "CurveName", "Data" }));
        Assert.That(shape["Data"]["properties"].AsBsonDocument.Names, Is.EquivalentTo(new[] { "ON", "TN" }));
        Assert.That(node["additionalProperties"].AsBsonDocument.Contains("required"), Is.False);
        var optional = review.Field(map + "/additionalProperties/properties/CurveName");
        Assert.That((optional.Observation.Present, optional.Eligible), Is.EqualTo((1L, 3L)));
        var on = review.Field(map + "/additionalProperties/properties/Data/properties/ON");
        Assert.That((on.Observation.Present, on.Eligible), Is.EqualTo((2L, 3L)));
        Assert.That(review.Fields.Any(x => x.Name == "XAU_LIBOR" || x.Name == "EUR_LIBOR"), Is.False);
        Assert.That(SchemaKeywords.CheckNative(schema), Is.Empty);
        Assert.That(SchemaEditorSession.Parse(SchemaEditorSession.Format(schema)), Is.EqualTo(schema));

        var leaves = review.Fields.Where(x => x.Children.Count == 0).ToArray();
        review.MarkReviewed(leaves[..^1].Select(x => x.SchemaPath));
        Assert.That(review.IsComplete(review.Field(map)), Is.False, "A shared object must stay until its last nested field is reviewed.");
        review.MarkReviewed([leaves[^1].SchemaPath]);
        Assert.That(review.IsComplete(review.Field(map)), Is.True);
    }

    [Test]
    public async Task ConfiguredMapsPoolBeforePathBudgetsAndAllowNewTagsAtNestedLevels()
    {
        const string map = "/properties/RhoDetails/properties/OpeningRho";
        var tags = new BsonDocument(Enumerable.Range(0, 1000).Select(i =>
            new BsonElement($"tag{i}", new BsonDocument { ["Ccy"] = "A", ["Data"] = new BsonDocument("ON", i) })));
        var document = new BsonDocument("RhoDetails", new BsonDocument("OpeningRho", tags));
        var profile = new SchemaDiscovery(maxNodes: 10, enumLimit: 0, mapPaths: [map]);
        await profile.Run(Documents(document), null, CancellationToken.None);
        Assert.That(profile.TruncatedPaths, Is.Empty);
        var root = profile.Root.Properties["RhoDetails"].Properties["OpeningRho"];
        Assert.That(root.Properties, Is.Empty);
        Assert.That(root.AdditionalProperties!.Present, Is.EqualTo(1000));
        var review = new SchemaDiscoveryReviewModel(profile.Root);
        var secondMap = map + "/additionalProperties/properties/Data";
        var nested = review.WithMaps([secondMap]);
        var schema = nested.Proposal();
        var found = SchemaDiscoveryReviewModel.FindMaps(schema);
        Assert.That(found, Does.Contain(map).And.Contain(secondMap));
        Assert.That(schema["properties"]["RhoDetails"]["properties"]["OpeningRho"]["additionalProperties"]["properties"]["Data"]["additionalProperties"]["bsonType"].AsString, Is.EqualTo("int"));
    }

    [Test]
    public async Task MapsInsideArrayItemsSupportEmptyAndEscapedTagNames()
    {
        var profile = new SchemaDiscovery(enumLimit: 0);
        await profile.Run(Documents(BsonDocument.Parse("""{"rows":[{"tags":{"":{"x":1}}},{"tags":{"a/b~c":{"x":2,"y":true}}}]}""")),
            null, CancellationToken.None);
        var review = new SchemaDiscoveryReviewModel(profile.Root);
        const string map = "/properties/rows/items/properties/tags";
        Assert.That(review.Field(map + "/properties/").Name, Is.EqualTo("(empty key)"));
        var projected = review.WithMaps([map]);
        var schema = projected.Proposal();
        Assert.That(SchemaDiscoveryReviewModel.FindMaps(schema), Does.Contain(map));
        Assert.That(projected.Field(map + "/additionalProperties/properties/y").Eligible, Is.EqualTo(2));
        Assert.That(schema["properties"]["rows"]["items"]["properties"]["tags"]["additionalProperties"]["properties"].AsBsonDocument.Names,
            Is.EquivalentTo(new[] { "x", "y" }));
    }

    [Test]
    public async Task BulkRequiredAndOptionalPreserveRulesAndUndoAsOneTransaction()
    {
        var profile = new SchemaDiscovery(enumLimit: 0);
        await profile.Run(Documents(BsonDocument.Parse("""{"SystemId":1,"Department":"A","TD":{"CP":"P","odd/~name":2}}""")), null, CancellationToken.None);
        var review = new SchemaDiscoveryReviewModel(profile.Root);
        var session = new SchemaEditorSession();
        session.Replace(BsonDocument.Parse("""{"description":"keep","properties":{"SystemId":{"minimum":0}}}"""));
        var original = session.Snapshot;
        var originalState = session.StateId;
        string[] selected = ["/properties/SystemId", "/properties/Department", "/properties/TD/properties/odd~1~0name"];
        var edited = review.UseShapes(session.Snapshot, selected);
        session.Replace(review.SetRequired(edited, selected, true));
        review.MarkReviewed(selected);
        Assert.That(session.Snapshot["required"].AsBsonArray, Is.EquivalentTo(new BsonArray { "SystemId", "Department" }));
        Assert.That(session.Snapshot["properties"]["TD"]["required"].AsBsonArray, Is.EqualTo(new BsonArray { "odd/~name" }));
        Assert.That(session.Snapshot["properties"]["SystemId"]["minimum"].AsInt32, Is.Zero);
        Assert.That(review.IsComplete(review.Field("/properties/SystemId")), Is.True);
        Assert.That(review.IsComplete(review.Field("/properties/TD")), Is.False);
        session.Undo();
        Assert.That(session.StateId, Is.EqualTo(originalState));
        Assert.That(session.Snapshot, Is.EqualTo(original));
        session.Redo();
        session.Replace(review.SetRequired(session.Snapshot, selected, false));
        Assert.That(session.Snapshot.Contains("required"), Is.False);
        Assert.That(session.Snapshot["properties"]["TD"].AsBsonDocument.Contains("required"), Is.False);
    }

    [Test]
    public async Task MapConversionCannotSilentlyOverwriteAdvancedRulesOrPartiallyApply()
    {
        var profile = new SchemaDiscovery(enumLimit: 0);
        await profile.Run(Documents(BsonDocument.Parse("""{"a":{"x":1},"b":{"y":2}}""")), null, CancellationToken.None);
        string[] maps = ["/properties/a", "/properties/b"];
        var review = new SchemaDiscoveryReviewModel(profile.Root).WithMaps(maps);
        var schema = BsonDocument.Parse("""{"properties":{"a":{},"b":{"dependencies":{"y":["z"]}}}}""");
        var original = schema.DeepClone();
        Assert.Throws<InvalidOperationException>(() => review.ApplyMaps(schema, maps));
        Assert.That(schema, Is.EqualTo(original));
        Assert.Throws<InvalidOperationException>(() => review.WithMaps(["", "/properties/a"]));
    }

    [Test]
    public async Task LargeBulkReviewCompletesClustersWithoutQuadraticPerFieldEdits()
    {
        var source = new BsonDocument(Enumerable.Range(0, 5000).Select(i => new BsonElement("field" + i, i)));
        var profile = new SchemaDiscovery(enumLimit: 0);
        await profile.Run(Documents(source), null, CancellationToken.None);
        var review = new SchemaDiscoveryReviewModel(profile.Root);
        var pointers = review.Root.Children.Select(x => x.SchemaPath).ToArray();
        var schema = review.SetRequired(review.UseShapes(new(), pointers), pointers, true);
        review.MarkReviewed(pointers);
        Assert.That(schema["required"].AsBsonArray.Count, Is.EqualTo(5000));
        Assert.That(review.IsComplete(review.Root), Is.True);
    }

    [Test]
    public async Task SharedDetailsChangeOnlyEditedRulesAndPreserveDifferentBsonConstraints()
    {
        var profile = new SchemaDiscovery(enumLimit: 0);
        await profile.Run(Documents(BsonDocument.Parse("""{"a":1,"b":2}""")), null, CancellationToken.None);
        var review = new SchemaDiscoveryReviewModel(profile.Root);
        var session = new SchemaEditorSession();
        session.Replace(BsonDocument.Parse("""
            {"properties":{"a":{"bsonType":"long","minimum":{"$numberLong":"9007199254740993"},"description":"a"},
            "b":{"bsonType":"long","minimum":{"$numberLong":"9007199254740994"},"description":"b"}}}
            """));
        var original = session.Snapshot;
        string[] selected = ["/properties/a", "/properties/b"];
        var common = review.CommonSchema(original, selected);
        Assert.That(common.Contains("minimum"), Is.False);
        var edited = common.DeepClone().AsBsonDocument;
        edited["maximum"] = new BsonDecimal128(Decimal128.Parse("9999999999999999.99"));
        session.Replace(review.EditDetails(original, selected, common, edited));
        foreach (var name in new[] { "a", "b" })
        {
            Assert.That(session.Snapshot["properties"][name]["minimum"], Is.EqualTo(original["properties"][name]["minimum"]));
            Assert.That(session.Snapshot["properties"][name]["description"], Is.EqualTo(original["properties"][name]["description"]));
            Assert.That(session.Snapshot["properties"][name]["maximum"].BsonType, Is.EqualTo(BsonType.Decimal128));
        }
        Assert.That(review.UseShapes(session.Snapshot, selected, false)["properties"]["a"]["bsonType"].AsString, Is.EqualTo("long"));
        session.Undo();
        Assert.That(session.Snapshot, Is.EqualTo(original));
    }

    [Test]
    public async Task SharedDetailsMergeNestedFieldsRemoveRulesAndRejectOverlappingEditsAtomically()
    {
        var profile = new SchemaDiscovery(enumLimit: 0);
        await profile.Run(Documents(BsonDocument.Parse("""{"a":{"x":1},"b":{"y":2}}""")), null, CancellationToken.None);
        var review = new SchemaDiscoveryReviewModel(profile.Root);
        var original = review.Proposal();
        string[] selected = ["/properties/a", "/properties/b"];
        var common = review.CommonSchema(original, selected);
        var edited = BsonDocument.Parse("""{"properties":{"extra":{"bsonType":"string"}}}""");
        var result = review.EditDetails(original, selected, common, edited);
        Assert.That(result["properties"]["a"]["properties"].AsBsonDocument.Names, Is.EquivalentTo(new[] { "x", "extra" }));
        Assert.That(result["properties"]["b"]["properties"].AsBsonDocument.Names, Is.EquivalentTo(new[] { "y", "extra" }));
        Assert.That(result["properties"]["a"].AsBsonDocument.Contains("bsonType"), Is.False);
        Assert.Throws<InvalidOperationException>(() => review.EditDetails(original, ["/properties/a", "/properties/a/properties/x"], new(), edited));
        Assert.That(original, Is.EqualTo(review.Proposal()));
    }

    [Test]
    public void SchemaMembershipHandlesEscapedFieldsMapsAndItemsWithoutConfusingBooleanOrTupleRules()
    {
        var schema = BsonDocument.Parse("""
            {"properties":{"a/b":{"properties":{"~tag":{}}},
            "tags":{"additionalProperties":{"properties":{"value":{}}}},
            "rows":{"items":{"properties":{"value":{}}}},
            "closed":{"additionalProperties":false},"tuple":{"items":[{}]}}}
            """);
        foreach (var pointer in new[] { "", "/properties/a~1b/properties/~0tag",
            "/properties/tags/additionalProperties/properties/value", "/properties/rows/items/properties/value" })
            Assert.That(SchemaDiscoveryReviewModel.ContainsNode(schema, pointer), Is.True, pointer);
        foreach (var pointer in new[] { "/properties/missing", "/properties/closed/additionalProperties",
            "/properties/tuple/items", "/properties/tuple/items/properties/value" })
            Assert.That(SchemaDiscoveryReviewModel.ContainsNode(schema, pointer), Is.False, pointer);
        Assert.That(SchemaDiscoveryReviewModel.ContainsNode(new BsonDocument(), ""), Is.False);
    }

    private static async IAsyncEnumerable<BsonDocument> Documents(params BsonDocument[] documents)
    {
        foreach (var document in documents) { await Task.Yield(); yield return document; }
    }

    private static async IAsyncEnumerable<BsonDocument> FailingDocuments([EnumeratorCancellation] CancellationToken token = default)
    {
        await Task.Yield();
        token.ThrowIfCancellationRequested();
        yield return new BsonDocument("x", 1);
        throw new IOException("Cursor disconnected.");
    }
}
