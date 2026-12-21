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
using Microsoft.AspNetCore.Authorization;
using Rms.Risk.Mango.Interfaces;
using Rms.Risk.Mango.Services.Security;

namespace Tests.Rms.Risk.Mango;

[TestFixture]
internal class HealthProbeTests
{
    [Test]
    public void WhenDatabaseStatsAreUnshardedThenTopLevelValuesAreRead()
    {
        var stats = HealthDatabaseMetrics.FromBson(BsonDocument.Parse("{ collections: 3, objects: 10, indexes: 4, dataSize: 100, storageSize: 200, indexSize: 30 }"));

        Assert.That(stats.Collections, Is.EqualTo(3));
    }

    [Test]
    public void WhenDatabaseStatsHaveShardRawValuesThenShardValuesAreAggregatedOnce()
    {
        var stats = HealthDatabaseMetrics.FromBson(BsonDocument.Parse("{ collections: 99, raw: { 'shard1/host': { collections: 2, objects: 4, dataSize: 10 }, 'shard2/host': { collections: 3, objects: 6, dataSize: 20 } } }"));

        Assert.That(stats.Objects, Is.EqualTo(10));
    }

    [Test]
    public void WhenTopLevelStatsAndShardStatsArePresentThenTopLevelCountsTakePrecedence()
    {
        var stats = HealthDatabaseMetrics.FromBson(BsonDocument.Parse("{ collections: 3, raw: { a: { collections: 3 }, b: { collections: 3 } } }"));

        Assert.That(stats.Collections, Is.EqualTo(3));
    }

    [Test]
    public void WhenShardedStatsHavePerShardIndexesThenPerShardMinMaxAndTotalAreAvailable()
    {
        var stats = HealthDatabaseMetrics.FromBson(BsonDocument.Parse(
            "{ collections: 121, indexes: 581, raw: { 'shard0/h1:27017': { collections: 41, indexes: 59 }, 'shard1/h2:27017': { collections: 40, indexes: 58 }, 'shard2/h3:27017': { collections: 40, indexes: 58 } } }"));

        Assert.Multiple(() =>
        {
            Assert.That(stats.Collections, Is.EqualTo(121));
            Assert.That(stats.CollectionShardCount, Is.EqualTo(3));
            Assert.That(stats.MinShardCollections, Is.EqualTo(40));
            Assert.That(stats.MaxShardCollections, Is.EqualTo(41));
            Assert.That(stats.Indexes, Is.EqualTo(581));
            Assert.That(stats.IndexShardCount, Is.EqualTo(3));
            Assert.That(stats.MinShardIndexes, Is.EqualTo(58));
            Assert.That(stats.MaxShardIndexes, Is.EqualTo(59));
        });
    }

    [Test]
    public void WhenUnshardedStatsHaveIndexesThenPerShardRangeIsNotSet()
    {
        var stats = HealthDatabaseMetrics.FromBson(BsonDocument.Parse("{ collections: 40, indexes: 58 }"));

        Assert.Multiple(() =>
        {
            Assert.That(stats.Collections, Is.EqualTo(40));
            Assert.That(stats.CollectionShardCount, Is.EqualTo(0));
            Assert.That(stats.MinShardCollections, Is.Null);
            Assert.That(stats.MaxShardCollections, Is.Null);
            Assert.That(stats.Indexes, Is.EqualTo(58));
            Assert.That(stats.IndexShardCount, Is.EqualTo(0));
            Assert.That(stats.MinShardIndexes, Is.Null);
            Assert.That(stats.MaxShardIndexes, Is.Null);
        });
    }

    [Test]
    public void WhenStorageFreeSpaceIsReportedThenItIsAvailable()
    {
        var stats = HealthDatabaseMetrics.FromBson(BsonDocument.Parse("{ freeStorageSize: 1024, storageSize: 4096 }"));

        Assert.That(stats.FreeStorageBytes, Is.EqualTo(1024));
    }

    [Test]
    public void WhenRawStatsHaveShardHostsThenOnlyShardNamesAreShown()
    {
        var slices = HealthDatabaseMetrics.StorageFromBson(BsonDocument.Parse("{ raw: { 'shard0/host:27017': { storageSize: 2048, freeStorageSize: 512, indexSize: 1024, indexFreeStorageSize: 256 } } }"));

        Assert.That(slices[0].Name, Is.EqualTo("shard0"));
    }

    [Test]
    public void WhenRawStatsHaveFreeStorageThenUsedStorageIsAllocatedMinusFree()
    {
        var slices = HealthDatabaseMetrics.StorageFromBson(BsonDocument.Parse("{ raw: { shard0: { storageSize: 2048, freeStorageSize: 512 } } }"));

        Assert.That(slices[0].UsedStorageBytes, Is.EqualTo(1536));
    }

    [Test]
    public void WhenRawStatsHaveFreeIndexThenUsedIndexIsAllocatedMinusFree()
    {
        var slices = HealthDatabaseMetrics.StorageFromBson(BsonDocument.Parse("{ raw: { shard0: { indexSize: 1024, indexFreeStorageSize: 256 } } }"));

        Assert.That(slices[0].UsedIndexBytes, Is.EqualTo(768));
    }

    [Test]
    public void WhenStatsAreUnshardedThenStorageHasOneDatabaseSlice()
    {
        var slices = HealthDatabaseMetrics.StorageFromBson(BsonDocument.Parse("{ storageSize: 2048, indexSize: 256 }"));

        Assert.That(slices[0].Name, Is.EqualTo("Selected database"));
    }

    [Test]
    public void WhenFreeStorageIsOmittedThenItIsNotReportedAsZero()
    {
        var slices = HealthDatabaseMetrics.StorageFromBson(BsonDocument.Parse("{ storageSize: 2048 }"));

        Assert.That(slices[0].FreeStorageBytes, Is.Null);
    }

    [Test]
    public void WhenTopLevelFreeStorageExistsButShardFreeStorageIsMissingThenTotalIsReported()
    {
        var stats = HealthDatabaseMetrics.FromBson(BsonDocument.Parse("{ freeStorageSize: 128, raw: { shard0: { storageSize: 2048 } } }"));

        Assert.That(stats.FreeStorageReported, Is.True);
    }

    [Test]
    public void WhenSomeShardsOmitFreeIndexSpaceThenTheTotalIsNotReported()
    {
        var stats = HealthDatabaseMetrics.FromBson(BsonDocument.Parse("{ raw: { shard0: { indexFreeStorageSize: 16 }, shard1: { indexSize: 128 } } }"));

        Assert.That(stats.FreeIndexReported, Is.False);
    }

    [Test]
    public async Task WhenRouterRespondsButMembersCannotBeCheckedThenEndpointIsResponding()
    {
        var (probe, admin, _) = CreateProbe(true, false);
        SetupShardedRouter(admin, 1);
        admin.Setup(x => x.RunCommand(It.Is<BsonDocument>(d => d.Contains("dbStats") || d.Contains("serverStatus")), null, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TimeoutException());

        var result = await probe.CheckAsync("app", "app", CancellationToken.None);

        Assert.That(result.EndpointResponding, Is.True);
    }

    [Test]
    public async Task WhenNoProbeRespondsThenConnectivityIsNotConfirmed()
    {
        var (probe, admin, _) = CreateProbe(false);
        admin.Setup(x => x.RunCommand(It.Is<BsonDocument>(d => d.Contains("dbStats") || d.Contains("serverStatus")), null, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TimeoutException());

        var result = await probe.CheckAsync("app", "app", CancellationToken.None);

        Assert.That(result.EndpointResponding, Is.False);
    }

    [Test]
    public void WhenServerStatusHasTrafficThenReceivedBytesAreAvailable()
    {
        var stats = HealthInstanceMetrics.FromBson(BsonDocument.Parse("{ network: { bytesIn: 1234, numRequests: 7 }, mem: { resident: 128 }, opcounters: { insert: 4 } }"));

        Assert.That(stats.BytesIn, Is.EqualTo(1234));
    }

    [Test]
    public void WhenServerStatusHasOperationsThenInsertCountIsAvailable()
    {
        var stats = HealthInstanceMetrics.FromBson(BsonDocument.Parse("{ opcounters: { insert: 4 } }"));

        Assert.That(stats.InsertOps, Is.EqualTo(4));
    }

    [Test]
    public void WhenServerStatusOmitsTrafficThenReceivedBytesAreUnavailable()
    {
        var stats = HealthInstanceMetrics.FromBson(new BsonDocument());

        Assert.That(stats.BytesIn, Is.Null);
    }

    [Test]
    public async Task WhenFeatureCompatibilityIsAvailableThenItIsDisplayed()
    {
        var (probe, admin, _) = CreateProbe(false);
        admin.Setup(x => x.RunCommand(It.Is<BsonDocument>(d => d.Contains("getParameter")), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(BsonDocument.Parse("{ featureCompatibilityVersion: { version: '8.0' } }"));

        var result = await probe.CheckAsync("app", "app", CancellationToken.None);

        Assert.That(result.FeatureCompatibilityVersion, Is.EqualTo("8.0"));
    }

    [Test]
    public async Task WhenFeatureCompatibilityIsDeniedThenItIsMarkedUnavailable()
    {
        var (probe, admin, _) = CreateProbe(false);
        admin.Setup(x => x.RunCommand(It.Is<BsonDocument>(d => d.Contains("getParameter")), null, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new UnauthorizedAccessException());

        var result = await probe.CheckAsync("app", "app", CancellationToken.None);

        Assert.That(result.FeatureCompatibilityError, Is.EqualTo("Feature compatibility is unavailable or access was denied."));
    }

    [Test]
    public async Task WhenUserHasReadOnlyAccessThenWriteAccessIsNotShown()
    {
        var (probe, _, _) = CreateProbe(false);

        var result = await probe.CheckAsync("app", "app", CancellationToken.None);

        Assert.That(result.CanWrite, Is.False);
    }

    [Test]
    public async Task WhenUserHasReadOnlyAccessThenTopologyIsNotProbed()
    {
        var (probe, admin, _) = CreateProbe(false);

        var result = await probe.CheckAsync("app", "app", CancellationToken.None);

        Assert.That(result.CanViewTopology, Is.False);
        admin.Verify(x => x.RunCommand(It.Is<BsonDocument>(d => d.Contains("hello") || d.Contains("listShards") || d.Contains("replSetGetStatus")), null, It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task WhenReplicaHasNoPrimaryThenTopologyIsCritical()
    {
        var (probe, admin, _) = CreateProbe(true);
        admin.Setup(x => x.RunCommand(It.Is<BsonDocument>(d => d.Contains("hello")), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(BsonDocument.Parse("{ ok: 1, setName: 'rs0' }"));
        admin.Setup(x => x.RunCommand(It.Is<BsonDocument>(d => d.Contains("replSetGetStatus")), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(BsonDocument.Parse("{ members: [{ name: 'node1', stateStr: 'SECONDARY', health: 1 }] }"));

        var result = await probe.CheckAsync("app", "app", CancellationToken.None);

        Assert.That(result.TopologyState, Is.EqualTo(HealthState.Critical));
    }

    [Test]
    public async Task WhenShardedClusterHasUnreachableShardThenStatusIsUnknown()
    {
        var (probe, admin, session) = CreateProbe(true);
        admin.Setup(x => x.RunCommand(It.Is<BsonDocument>(d => d.Contains("hello")), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(BsonDocument.Parse("{ ok: 1, msg: 'isdbgrid' }"));
        admin.Setup(x => x.RunCommand(It.Is<BsonDocument>(d => d.Contains("listShards")), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(BsonDocument.Parse("{ shards: [{ _id: 'rs0', host: 'rs0/node1:27017' }] }"));
        session.Setup(x => x.GetShardConnection("node1", 27017, "admin")).Throws(new TimeoutException());

        var result = await probe.CheckAsync("app", "app", CancellationToken.None);

        Assert.That(result.TopologyState, Is.EqualTo(HealthState.Unknown));
    }

    [Test]
    public async Task WhenStandaloneIsResponsiveThenNoReplicaIsRequired()
    {
        var (probe, admin, _) = CreateProbe(true);
        admin.Setup(x => x.RunCommand(It.Is<BsonDocument>(d => d.Contains("hello")), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BsonDocument("ok", 1));

        var result = await probe.CheckAsync("app", "app", CancellationToken.None);

        Assert.That(result.TopologyState, Is.EqualTo(HealthState.Healthy));
    }

    [Test]
    public async Task WhenStandaloneShardRespondsThenShardIsHealthy()
    {
        var (probe, admin, session) = CreateProbe(true);
        admin.Setup(x => x.RunCommand(It.Is<BsonDocument>(d => d.Contains("hello")), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(BsonDocument.Parse("{ ok: 1, msg: 'isdbgrid' }"));
        admin.Setup(x => x.RunCommand(It.Is<BsonDocument>(d => d.Contains("listShards")), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(BsonDocument.Parse("{ shards: [{ _id: 'shard1', host: 'node1:27017' }] }"));
        var shard = new Mock<IMongoDbDatabaseAdminService>();
        shard.Setup(x => x.RunCommand(It.Is<BsonDocument>(d => d.Contains("hello")), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BsonDocument("ok", 1));
        session.Setup(x => x.GetShardConnection("node1", 27017, "admin")).Returns(shard.Object);

        var result = await probe.CheckAsync("app", "app", CancellationToken.None);

        Assert.That(result.TopologyState, Is.EqualTo(HealthState.Healthy));
    }

    [Test]
    public async Task WhenDirectConnectionIsDisabledThenShardHealthIsUnverified()
    {
        var (probe, admin, _) = CreateProbe(true, false);
        SetupShardedRouter(admin, 1);

        var result = await probe.CheckAsync("app", "app", CancellationToken.None);

        Assert.That(result.Shards[0].State, Is.EqualTo(HealthState.Unknown));
    }

    [Test]
    public async Task WhenDirectConnectionIsDisabledThenNoShardConnectionIsCreated()
    {
        var (probe, admin, session) = CreateProbe(true, false);
        SetupShardedRouter(admin, 1);

        await probe.CheckAsync("app", "app", CancellationToken.None);

        session.Verify(x => x.GetShardConnection(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string>()), Times.Never);
    }

    [Test]
    public async Task WhenRouterMarksShardInactiveThenTopologyIsCriticalWithoutDirectConnection()
    {
        var (probe, admin, _) = CreateProbe(true, false);
        SetupShardedRouter(admin, 0);

        var result = await probe.CheckAsync("app", "app", CancellationToken.None);

        Assert.That(result.TopologyState, Is.EqualTo(HealthState.Critical));
    }

    [Test]
    public async Task WhenMultipleRoutersAreConfiguredThenMinAndMaxUptimesAreCollected()
    {
        var (probe, _, session) = CreateProbe(false, false, "mongodb://router1:27017,router2:27018/app");
        var router1 = new Mock<IMongoDbDatabaseAdminService>();
        router1.Setup(x => x.RunCommand(It.Is<BsonDocument>(d => d.Contains("serverStatus")), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(BsonDocument.Parse("{ uptime: 24920 }"));
        var router2 = new Mock<IMongoDbDatabaseAdminService>();
        router2.Setup(x => x.RunCommand(It.Is<BsonDocument>(d => d.Contains("serverStatus")), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(BsonDocument.Parse("{ uptime: 1170179 }"));
        session.Setup(x => x.GetShardConnection("router1", 27017, "admin")).Returns(router1.Object);
        session.Setup(x => x.GetShardConnection("router2", 27018, "admin")).Returns(router2.Object);

        var result = await probe.CheckAsync("app", "app", CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.UptimeNodeCount, Is.EqualTo(2));
            Assert.That(result.MinUptimeSeconds, Is.EqualTo(24920));
            Assert.That(result.MaxUptimeSeconds, Is.EqualTo(1170179));
        });
    }

    [Test]
    public async Task WhenOneConfiguredRouterFailsUptimeProbeThenRemainingRoutersAreReported()
    {
        var (probe, _, session) = CreateProbe(false, false, "mongodb://router1:27017,router2:27017,router3:27017/app");
        var router1 = new Mock<IMongoDbDatabaseAdminService>();
        router1.Setup(x => x.RunCommand(It.Is<BsonDocument>(d => d.Contains("serverStatus")), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(BsonDocument.Parse("{ uptime: 300 }"));
        var router3 = new Mock<IMongoDbDatabaseAdminService>();
        router3.Setup(x => x.RunCommand(It.Is<BsonDocument>(d => d.Contains("serverStatus")), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(BsonDocument.Parse("{ uptime: 900 }"));
        session.Setup(x => x.GetShardConnection("router1", 27017, "admin")).Returns(router1.Object);
        session.Setup(x => x.GetShardConnection("router2", 27017, "admin")).Throws(new TimeoutException());
        session.Setup(x => x.GetShardConnection("router3", 27017, "admin")).Returns(router3.Object);

        var result = await probe.CheckAsync("app", "app", CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.InstanceError, Is.Null);
            Assert.That(result.UptimeNodeCount, Is.EqualTo(2));
            Assert.That(result.MinUptimeSeconds, Is.EqualTo(300));
            Assert.That(result.MaxUptimeSeconds, Is.EqualTo(900));
        });
    }

    [Test]
    public async Task WhenAllDirectRouterUptimeProbesFailThenPrimaryServerStatusUptimeIsUsed()
    {
        var (probe, _, session) = CreateProbe(false, false, "mongodb://router1:27017,router2:27017/app");
        session.Setup(x => x.GetShardConnection(It.IsAny<string>(), It.IsAny<int>(), "admin")).Throws(new TimeoutException());

        var result = await probe.CheckAsync("app", "app", CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.InstanceError, Is.Null);
            Assert.That(result.UptimeNodeCount, Is.EqualTo(1));
            Assert.That(result.MinUptimeSeconds, Is.EqualTo(100));
            Assert.That(result.MaxUptimeSeconds, Is.EqualTo(100));
        });
    }

    [Test]
    public async Task WhenSingleServerIsConfiguredThenDirectUptimeProbeIsNotUsed()
    {
        var (probe, _, session) = CreateProbe(false, false, "mongodb://router1:27017/app");

        var result = await probe.CheckAsync("app", "app", CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.UptimeNodeCount, Is.EqualTo(1));
            Assert.That(result.MinUptimeSeconds, Is.EqualTo(100));
            Assert.That(result.MaxUptimeSeconds, Is.EqualTo(100));
        });
        session.Verify(x => x.GetShardConnection(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string>()), Times.Never);
    }

    private static void SetupShardedRouter(Mock<IMongoDbDatabaseAdminService> admin, int state)
    {
        admin.Setup(x => x.RunCommand(It.Is<BsonDocument>(d => d.Contains("hello")), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(BsonDocument.Parse("{ ok: 1, msg: 'isdbgrid' }"));
        admin.Setup(x => x.RunCommand(It.Is<BsonDocument>(d => d.Contains("listShards")), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BsonDocument("shards", new BsonArray
            {
                new BsonDocument { { "_id", "shard1" }, { "host", "node1:27017" }, { "state", state } }
            }));
    }

    private static (HealthProbe Probe, Mock<IMongoDbDatabaseAdminService> Admin, Mock<IUserSession> Session) CreateProbe(
        bool isAdmin, bool directConnection = true, string mongoDbUrl = "<<NOT SET>>")
    {
        var admin = new Mock<IMongoDbDatabaseAdminService>();
        admin.Setup(x => x.RunCommand(It.Is<BsonDocument>(d => d.Contains("dbStats")), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(BsonDocument.Parse("{ collections: 2, objects: 5 }"));
        admin.Setup(x => x.RunCommand(It.Is<BsonDocument>(d => d.Contains("serverStatus")), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(BsonDocument.Parse("{ version: '8.0', uptime: 100, connections: { current: 4, available: 50 } }"));
        admin.Setup(x => x.RunCommand(It.Is<BsonDocument>(d => d.Contains("buildInfo")), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BsonDocument());
        admin.Setup(x => x.RunCommand(It.Is<BsonDocument>(d => d.Contains("getParameter")), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BsonDocument());
        var session = new Mock<IUserSession>();
        session.Setup(x => x.GetCustomAdmin("app", It.IsAny<string>())).Returns(admin.Object);
        session.SetupGet(x => x.DatabaseConfig).Returns(new MongoDbConfigRecord { DirectConnection = directConnection, MongoDbUrl = mongoDbUrl });
        session.Setup(x => x.CanAccess(It.IsAny<IAuthorizationService>(), It.IsAny<string>(), "app"))
            .ReturnsAsync((IAuthorizationService _, string policy, string _) => policy == DatabaseAccessPolicyExtensions.ReadAccessPolicy || isAdmin);
        var authorization = new Mock<IAuthorizationService>();
        return (new HealthProbe(session.Object, authorization.Object), admin, session);
    }
}
