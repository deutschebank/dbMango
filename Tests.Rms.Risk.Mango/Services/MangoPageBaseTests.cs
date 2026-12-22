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
using Rms.Risk.Mango.Interfaces;
using Rms.Risk.Mango.Shared;

namespace Tests.Rms.Risk.Mango.Services;

[TestFixture]
internal class MangoPageBaseTests
{
    private sealed class FakeNavigationManager : NavigationManager
    {
        public FakeNavigationManager(string baseUri)
        {
            Initialize(baseUri, baseUri);
        }

        protected override void NavigateToCore(string uri, bool forceLoad)
        {
        }
    }

    private sealed class TestCollectionPage : MangoCollectionPageBase
    {
        protected override string PageRoutePrefix => "user/find";

        public int DatabaseChangedCount   { get; private set; }
        public int InstanceChangedCount   { get; private set; }
        public int CollectionChangedCount { get; private set; }

        public void Configure(
            NavigationManager      nav,
            IUserSession           session,
            IBrowserInteropService browserInterop)
        {
            NavigationManager = nav;
            UserSession       = session;
            BrowserInterop    = browserInterop;
        }

        public void SetDatabase(string value)         => Database = value;
        public void SetDatabaseInstance(string value) => DatabaseInstance = value;
        public void SetCollection(string value)       => SelectedCollection = value;
        public void ApplyRoutes()                     => ApplyCollectionRouteParametersToSession();
        public string GetBuiltUrl()                   => BuildSyncUrl();

        protected override void OnDatabaseChanged()         => DatabaseChangedCount++;
        protected override void OnDatabaseInstanceChanged() => InstanceChangedCount++;
        protected override void OnCollectionChanged()       => CollectionChangedCount++;
    }

    [Test]
    public void ApplyCollectionRouteParametersToSession_HydratesRouteAndSessionBidirectionally()
    {
        var session = new Mock<IUserSession>();
        session.SetupProperty(x => x.Database, "DefaultDb");
        session.SetupProperty(x => x.DatabaseInstance, "defaultInst");
        session.SetupProperty(x => x.Collection, "defaultColl");

        var browser = new Mock<IBrowserInteropService>();
        var page    = new TestCollectionPage();
        page.Configure(new FakeNavigationManager("https://localhost/"), session.Object, browser.Object);
        ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            [nameof(MangoPageBase.DatabaseStr)]             = "Trading",
            [nameof(MangoCollectionPageBase.CollectionStr)] = "trades"
        }).SetParameterProperties(page);

        page.ApplyRoutes();

        Assert.AreEqual("Trading", session.Object.Database);
        Assert.AreEqual("defaultInst", page.DatabaseInstanceStr);
        Assert.AreEqual("trades", session.Object.Collection);
        Assert.AreEqual("https://localhost/user/find/Trading/defaultInst/trades", page.GetBuiltUrl());
    }

    [Test]
    public void PropertySetters_NotifyHooksAndSyncUrlOnlyOnChange()
    {
        var session = new Mock<IUserSession>();
        session.SetupProperty(x => x.Database, "Db1");
        session.SetupProperty(x => x.DatabaseInstance, "Inst1");
        session.SetupProperty(x => x.Collection, "Coll1");

        var syncedUrls = new List<string>();
        var browser    = new Mock<IBrowserInteropService>();
        browser.Setup(x => x.ChangeUrlAsync(It.IsAny<string>()))
               .Callback<string>(url => syncedUrls.Add(url))
               .Returns(Task.CompletedTask);

        var page = new TestCollectionPage();
        page.Configure(new FakeNavigationManager("https://localhost/"), session.Object, browser.Object);

        page.SetDatabase("Db1");
        Assert.AreEqual(0, page.DatabaseChangedCount);
        Assert.AreEqual(0, syncedUrls.Count);

        page.SetDatabase("Db2");
        page.SetDatabaseInstance("Inst2");
        page.SetCollection("Coll2");

        Assert.AreEqual(1, page.DatabaseChangedCount);
        Assert.AreEqual(1, page.InstanceChangedCount);
        Assert.AreEqual(1, page.CollectionChangedCount);
        Assert.AreEqual(3, syncedUrls.Count);
        Assert.AreEqual("https://localhost/user/find/Db2/Inst2/Coll2", syncedUrls[^1]);
    }
}
