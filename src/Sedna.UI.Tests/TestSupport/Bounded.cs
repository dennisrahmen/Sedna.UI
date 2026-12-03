namespace Sedna.UI.Tests.TestSupport;

/// <summary>
/// A wait that fixture code does on the driver, the browser or the server, with a limit and a
/// message that names it.
/// </summary>
/// <remarks>
/// A test's own waits are bounded by Playwright and by <c>--blame-hang</c>; a fixture's are
/// not. Starting the driver, closing a browser and stopping the server wait on another
/// process, and one that never answers holds the whole run silent until the job is
/// cancelled. Every such await in a fixture goes through <see cref="Within{T}"/> or
/// <see cref="Within"/>, so the run fails at the wait, naming it.
/// </remarks>
internal static class Bounded
{
    /// <summary>Long enough for a loaded runner to start a browser, short enough to fail well inside a job.</summary>
    public static readonly TimeSpan Start = TimeSpan.FromSeconds(60);

    /// <summary>The same for closing what was started.</summary>
    public static readonly TimeSpan Stop = TimeSpan.FromSeconds(30);

    public static async Task<T> Within<T>(Task<T> task, TimeSpan limit, string what)
    {
        await Within((Task)task, limit, what);
        return await task;
    }

    public static async Task Within(Task task, TimeSpan limit, string what)
    {
        try
        {
            await task.WaitAsync(limit);
        }
        catch (TimeoutException) when (!task.IsCompleted)
        {
            throw new TimeoutException($"{what} did not finish within {limit.TotalSeconds:0} s. It waits on another process (the Playwright driver, the browser or the server), and that process is not answering.");
        }
    }
}
