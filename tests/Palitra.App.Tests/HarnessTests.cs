using System.Reflection;
using System.Runtime.CompilerServices;
using Xunit;

namespace Palitra.App.Tests;

public class HarnessTests
{
    [Fact]
    public async Task An_async_test_that_fails_after_waiting_is_reported() =>
        await Assert.ThrowsAsync<InvalidOperationException>(() => Ui.Run(async () =>
        {
            await Task.Delay(20);
            throw new InvalidOperationException();
        }));

    [Fact]
    public async Task An_async_test_that_hangs_fails()
    {
        var never = new TaskCompletionSource();
        await Assert.ThrowsAsync<TimeoutException>(() => Ui.Run(() => never.Task, TimeSpan.FromMilliseconds(200)));
        never.SetResult(); // the session's thread waits for it, and other tests need that thread
    }

    /// <summary>
    /// An async void method, which is what an async lambda passed as an Action becomes,
    /// returns at its first await, so nothing it asserts afterwards can fail the test.
    /// </summary>
    [Fact]
    public void No_test_code_is_async_void()
    {
        const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public
            | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        var found = typeof(HarnessTests).Assembly.GetTypes()
            .SelectMany(type => type.GetMethods(all))
            .Where(m => m.ReturnType == typeof(void) && m.IsDefined(typeof(AsyncStateMachineAttribute)))
            .Select(m => $"{m.DeclaringType!.FullName}.{m.Name}");
        Assert.Empty(found);
    }
}
