using Moq;
using NUnit.Framework;
using Rms.Risk.Mango.Interfaces;

namespace Tests.Rms.Risk.Mango.Services;

[TestFixture]
public class TaskNumberCheckTests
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
