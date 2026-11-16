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
internal class MenuServiceTests
{
    private readonly string _menu = "test-menu-" + Guid.NewGuid().ToString("N");

    [Test]
    public void AddMenuItem_GetReturnsItemsForRequestedMenuOnly()
    {
        var service = new MenuService();
        service.AddMenuItem(_menu, "Reports", "/reports");
        service.AddMenuItem(_menu + "-other", "Other", "/other");

        var items = service.Get(_menu);

        Assert.That(items, Has.Count.EqualTo(1));
        Assert.That(items[0].Title, Is.EqualTo("Reports"));
    }

    [Test]
    public void GetMenus_ReturnsDistinctSortedMenuNames()
    {
        var service = new MenuService();
        var first = _menu + "-a";
        var second = _menu + "-b";
        service.AddMenuItem(second, "Second", "/second");
        service.AddMenuItem(first, "First", "/first");
        service.AddMenuItem(first, "First again", "/first-again");

        var menus = service.GetMenus();

        Assert.That(menus, Does.Contain(first));
        Assert.That(menus, Does.Contain(second));
        Assert.That(menus.IndexOf(first), Is.LessThan(menus.IndexOf(second)));
    }
}
