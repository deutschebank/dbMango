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
using Blazored.Modal.Services;
using Rms.Risk.Mango.Interfaces;

namespace Tests.Rms.Risk.Mango.Services;

[TestFixture]
internal class ElevatedExecutionServiceTests
{
    [Test]
    public async Task RequestTicketAsync_WhenSessionHasValidTask_ReturnsTicketWithoutPromptingModal()
    {
        var session = new Mock<IUserSession>();
        session.Setup(x => x.HasValidTask(false)).ReturnsAsync(true);
        session.SetupGet(x => x.TaskNumber).Returns("CHG123");

        var modal   = new Mock<IModalService>(MockBehavior.Strict);
        var service = new ElevatedExecutionService();

        var invoked = false;
        var ticket  = await service.RequestTicketAsync(
            session.Object,
            fn =>
            {
                invoked = true;
                return fn();
            },
            modal.Object,
            checkExtraInfo: false);

        Assert.IsTrue(invoked);
        Assert.AreEqual("CHG123", ticket);
    }
}
