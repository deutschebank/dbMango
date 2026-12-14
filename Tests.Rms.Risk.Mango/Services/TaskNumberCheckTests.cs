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
using Rms.Risk.Mango.Interfaces;

namespace Tests.Rms.Risk.Mango.Services;

[TestFixture]
internal class TaskNumberCheckTests
{
    [Test]
    public async Task ValidTicketDoesNotPrompt()
    {
        var session = new Mock<IUserSession>();
        session.Setup(x => x.HasValidTask(true)).ReturnsAsync(true);
        session.SetupGet(x => x.TaskNumber).Returns("VALID");
        var ticket = await TaskNumberCheck.GetTicket(session.Object,
            _ => throw new AssertionException("Unexpected prompt."),
            _ => throw new AssertionException("Unexpected error."));
        Assert.That(ticket, Is.EqualTo("VALID"));
    }

    [Test]
    public async Task NewTicketIsCheckedWithRequestedScope()
    {
        var session = new Mock<IUserSession>();
        session.SetupProperty(x => x.TaskNumber);
        session.SetupSequence(x => x.HasValidTask(false)).ReturnsAsync(false).ReturnsAsync(true);
        var ticket = await TaskNumberCheck.GetTicket(session.Object, _ => Task.FromResult<string?>("NEW"),
            _ => throw new AssertionException("Unexpected error."), false);
        Assert.That(ticket, Is.EqualTo("NEW"));
        session.Verify(x => x.HasValidTask(false), Times.Exactly(2));
    }

    [Test]
    public async Task InvalidTicketReportsErrorAndCancellationDoesNotRecheck()
    {
        var session = new Mock<IUserSession>();
        session.Setup(x => x.HasValidTask(true)).ReturnsAsync(false);
        session.SetupGet(x => x.TaskCheckError).Returns("Closed execution window");
        string? message = null;
        var ticket = await TaskNumberCheck.GetTicket(session.Object, _ => Task.FromResult<string?>("INVALID"),
            error => { message = error; return Task.CompletedTask; });
        Assert.That(ticket, Is.Null);
        Assert.That(message, Is.EqualTo("Closed execution window"));

        session.Invocations.Clear();
        ticket = await TaskNumberCheck.GetTicket(session.Object, _ => Task.FromResult<string?>(null),
            _ => throw new AssertionException("Cancellation should not show another error."));
        Assert.That(ticket, Is.Null);
        session.Verify(x => x.HasValidTask(true), Times.Once);
    }
}
