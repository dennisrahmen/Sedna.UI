using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Packaging;

/// <summary><see cref="Bounded"/> fails a fixture's wait with the wait's name, and passes what finishes.</summary>
public class BoundedTests
{
    [Fact]
    public async Task A_wait_that_never_finishes_fails_with_its_name()
    {
        var ex = await Assert.ThrowsAsync<TimeoutException>(() =>
            Bounded.Within(new TaskCompletionSource().Task, TimeSpan.FromMilliseconds(50), "Closing the browser"));
        Assert.Contains("Closing the browser did not finish", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_wait_that_finishes_returns_its_result() =>
        Assert.Equal(7, await Bounded.Within(Task.FromResult(7), TimeSpan.FromSeconds(5), "Anything"));

    [Fact]
    public async Task A_task_that_fails_keeps_its_own_exception() =>
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Bounded.Within(Task.FromException(new InvalidOperationException("own")), TimeSpan.FromSeconds(5), "Anything"));
}
