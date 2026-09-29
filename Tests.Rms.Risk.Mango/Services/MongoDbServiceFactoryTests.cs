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

namespace Tests.Rms.Risk.Mango.Services;

[TestFixture]
public class MongoDbServiceFactoryTests
{
    [Test]
    public void GetConfig_UsesConfiguredDatabaseWhenNoOverrideIsProvided()
    {
        var config = new MongoDbConfigRecord { MongoDbDatabase = "configured" };

        var result = MongoDbServiceFactory.GetConfig(config, string.Empty);

        Assert.That(result, Is.SameAs(config));
    }

    [Test]
    public void GetConfig_ClonesConfigAndAppliesDatabaseInstanceOverride()
    {
        var config = new MongoDbConfigRecord { MongoDbDatabase = "configured" };

        var result = MongoDbServiceFactory.GetConfig(config, "instance");

        Assert.That(result, Is.Not.SameAs(config));
        Assert.That(result.MongoDbDatabase, Is.EqualTo("instance"));
        Assert.That(config.MongoDbDatabase, Is.EqualTo("configured"));
    }

    [Test]
    public void GetConfig_UsesDefaultDatabaseProvidedByNewConfig()
    {
        var config = new MongoDbConfigRecord();

        var result = MongoDbServiceFactory.GetConfig(config, string.Empty);

        Assert.That(result, Is.SameAs(config));
        Assert.That(result.MongoDbDatabase, Is.Not.Empty);
    }
}
