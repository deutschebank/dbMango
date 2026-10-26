namespace Rms.Risk.Mango.Interfaces;

public static class TaskNumberCheck
{
    public static async Task<string?> GetTicket(
        IUserSession session,
        Func<string?, Task<string?>> requestTicket,
        Func<string, Task> reportError,
        bool checkExtraInfo = true)
    {
        if (await session.HasValidTask(checkExtraInfo))
            return session.TaskNumber;

        var ticket = await requestTicket(session.TaskNumber);
        if (string.IsNullOrWhiteSpace(ticket))
            return null;
        session.TaskNumber = ticket;
        if (await session.HasValidTask(checkExtraInfo))
            return session.TaskNumber;

        await reportError(session.TaskCheckError ?? $"The given task number is not valid: {ticket}");
        return null;
    }
}
