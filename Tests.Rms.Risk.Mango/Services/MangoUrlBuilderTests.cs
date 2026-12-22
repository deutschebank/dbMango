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
internal class MangoUrlBuilderTests
{
    [Test]
    public void BuildRoute_HandlesBaseOnlyAndDatabaseSegments()
    {
        Assert.AreEqual(
            "https://localhost/admin/roles",
            MangoUrlBuilder.BuildRoute("https://localhost/", "/admin/roles/"));

        Assert.AreEqual(
            "https://localhost/admin/roles/Trading",
            MangoUrlBuilder.BuildRoute("https://localhost/", "admin/roles", "Trading"));

        Assert.AreEqual(
            "https://localhost/admin/roles/Trading/prod",
            MangoUrlBuilder.BuildRoute("https://localhost", "admin/roles", "Trading", "prod"));

        Assert.AreEqual(
            "https://localhost/user/find/Trading/prod/trades",
            MangoUrlBuilder.BuildRoute("https://localhost/", "user/find", "Trading", "prod", "trades"));
    }

    [Test]
    public void BuildRoute_EscapesSegmentsAndQueryParametersAndSkipsEmptyValues()
    {
        var url = MangoUrlBuilder.BuildRoute(
            "https://localhost/",
            "admin/commands",
            "My DB",
            "inst/1",
            "my trades",
            new Dictionary<string, string?>
            {
                ["command"] = "Statistics",
                ["empty"]   = "",
                ["filter"]  = "a=b&c"
            });

        Assert.AreEqual(
            "https://localhost/admin/commands/My%20DB/inst%2F1/my%20trades?command=Statistics&filter=a%3Db%26c",
            url);
    }
}
