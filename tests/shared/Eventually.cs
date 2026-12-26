// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;

namespace Carbon.Testing;

/// <summary>
/// Waits for what another thread, a socket or a process brings about. The wait ends when the condition holds, however
/// many rounds that takes, and gives up only after <see cref="Limit"/> of real time, so that a loaded machine is slow
/// and not red.
/// </summary>
internal static class Eventually
{
    /// <summary>The longest a test waits for one condition.</summary>
    public static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    /// <summary>Waits until <paramref name="condition"/> holds and fails with <paramref name="because"/> if it never does.</summary>
    /// <param name="condition">What is waited for.</param>
    /// <param name="because">What it means that it did not happen.</param>
    /// <param name="step">What drives the work, run once before each pause: a world tick, a client frame.</param>
    /// <param name="pauseMilliseconds">How long the other side gets between two looks.</param>
    public static async Task UntilAsync(Func<bool> condition, string because, Action? step = null, int pauseMilliseconds = 10) =>
        (await HoldsAsync(condition, step, pauseMilliseconds).ConfigureAwait(true))
            .Should().BeTrue("{0}, within {1} seconds", because, Limit.TotalSeconds);

    /// <summary>The same for a test that asserts the outcome itself: <see langword="false"/> when the limit passed.</summary>
    /// <param name="condition">What is waited for.</param>
    /// <param name="step">What drives the work, run once before each pause.</param>
    /// <param name="pauseMilliseconds">How long the other side gets between two looks.</param>
    /// <param name="limit">Another <see cref="Limit"/>, longer for the start of a real process.</param>
    public static Task<bool> HoldsAsync(Func<bool> condition, Action? step = null, int pauseMilliseconds = 10, TimeSpan? limit = null) =>
        HoldsAsync(condition, () =>
        {
            step?.Invoke();
            return Task.CompletedTask;
        }, pauseMilliseconds, limit ?? Limit);

    /// <summary>The same as <see cref="UntilAsync(Func{bool}, string, Action?, int)"/> for work a step has to await.</summary>
    /// <param name="condition">What is waited for.</param>
    /// <param name="because">What it means that it did not happen.</param>
    /// <param name="step">What drives the work, awaited once before each pause.</param>
    /// <param name="pauseMilliseconds">How long the other side gets between two looks.</param>
    /// <param name="limit">A shorter <see cref="Limit"/>, for a suite whose CI step has its own time budget.</param>
    public static async Task UntilAsync(Func<bool> condition, string because, Func<Task> step, int pauseMilliseconds = 10, TimeSpan? limit = null) =>
        (await HoldsAsync(condition, step, pauseMilliseconds, limit ?? Limit).ConfigureAwait(true))
            .Should().BeTrue("{0}, within {1} seconds", because, (limit ?? Limit).TotalSeconds);

    /// <summary>
    /// Waits for a task that another thread brings to an end and fails with <paramref name="because"/> if it is still
    /// running after <see cref="Limit"/>. What the task itself throws is passed on.
    /// </summary>
    /// <param name="task">What is waited for.</param>
    /// <param name="because">What it means that it did not end.</param>
    /// <param name="ct">Ends the wait early, for a double that the code under test cancels.</param>
    public static async Task CompletesAsync(Task task, string because, CancellationToken ct = default)
    {
        try
        {
            await task.WaitAsync(Limit, ct).ConfigureAwait(false);
        }
        catch (TimeoutException) when (!task.IsCompleted)
        {
            false.Should().BeTrue("{0}, within {1} seconds", because, Limit.TotalSeconds);
        }
    }

    /// <summary>The same for a task with a result.</summary>
    /// <param name="task">What is waited for.</param>
    /// <param name="because">What it means that it did not end.</param>
    /// <param name="ct">Ends the wait early, for a double that the code under test cancels.</param>
    public static async Task<T> CompletesAsync<T>(Task<T> task, string because, CancellationToken ct = default)
    {
        await CompletesAsync((Task)task, because, ct).ConfigureAwait(false);
        return await task.ConfigureAwait(false);
    }

    private static async Task<bool> HoldsAsync(Func<bool> condition, Func<Task> step, int pauseMilliseconds, TimeSpan limit)
    {
        Stopwatch waited = Stopwatch.StartNew();
        while (!condition())
        {
            if (waited.Elapsed >= limit)
            {
                return false;
            }

            await step().ConfigureAwait(true);
            await Task.Delay(pauseMilliseconds).ConfigureAwait(true);
        }

        return true;
    }
}
