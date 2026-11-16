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
internal class ConnectedUserListTests
{
    [Test]
    public void Add_AddsUserToSnapshot()
    {
        var list = new ConnectedUserList();
        var user = new ConnectedUser { Name = "alice" };

        list.Add(user);

        Assert.That(list.Users, Does.Contain(user));
    }

    [Test]
    public void Remove_RemovesPreviouslyAddedUser()
    {
        var list = new ConnectedUserList();
        var user = new ConnectedUser { Name = "alice" };
        list.Add(user);

        list.Remove(user);

        Assert.That(list.Users, Does.Not.Contain(user));
    }

    [Test]
    public void Add_PreservesDistinctSessionsForSameUser()
    {
        var list = new ConnectedUserList();
        var first = new ConnectedUser { Name = "alice" };
        var second = new ConnectedUser { Name = "alice" };

        list.Add(first);
        list.Add(second);

        Assert.That(list.Users, Has.Count.EqualTo(2));
    }
}
