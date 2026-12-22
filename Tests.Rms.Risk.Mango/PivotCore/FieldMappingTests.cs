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
using Rms.Risk.Mango.Pivot.Core.Models;

namespace Tests.Rms.Risk.Mango.PivotCore;

[TestFixture]
internal class FieldMappingTests
{
    [Test]
    public void MapAndUnmapField_UseConfiguredIdentifier()
    {
        var mapping = new FieldMapping(true) { ["Trade.PV"] = new() { Id = 7 } };

        Assert.That(mapping.MapField("Trade.PV"), Is.EqualTo("f7"));
        Assert.That(mapping.UnmapField("f7"), Is.EqualTo("Trade.PV"));
    }

    [Test]
    public void IndexerAndContainsKey_SupportSpaceSeparatedAlias()
    {
        var mapping = new FieldMapping(true) { ["Trade PV"] = new() { Id = 1 } };

        Assert.That(mapping.ContainsKey("Trade.PV"), Is.True);
        Assert.That(mapping["Trade.PV"].Id, Is.EqualTo(1));
    }

    [Test]
    public void MapAllFields_ReplacesMappedReferencesButNotUnrelatedText()
    {
        var mapping = new FieldMapping(true) { ["PV"] = new() { Id = 3 } };

        var json = mapping.MapAllFields("{ \"value\": \"$PV\", \"description\": \"PV\" }", false);

        Assert.That(json, Does.Contain("$f3"));
        Assert.That(json, Does.Contain("\"PV\""));
    }
}
