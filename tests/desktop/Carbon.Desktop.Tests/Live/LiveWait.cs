// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Threading.Tasks;
using FluentAssertions;

namespace Carbon.Desktop.Tests.Live;

/// <summary>Waits for a condition of a live scenario, with one limit for all of them.</summary>
internal static class LiveWait
{
    private static readonly TimeSpan s_limit = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan s_askAgain = TimeSpan.FromMilliseconds(500);

    /// <summary>Runs frames until <paramref name="until"/> holds; fails after 10 seconds.</summary>
    /// <param name="frame">Moves the server and the clients on by one frame.</param>
    /// <param name="until">The condition.</param>
    /// <param name="expected">What the failure says was expected.</param>
    /// <param name="ask">Sends a query again, at the start and then every half second, for an answer the server only gives when asked.</param>
    public static async Task UntilAsync(Func<Task> frame, Func<bool> until, string expected, Action? ask = null)
    {
        Stopwatch clock = Stopwatch.StartNew();
        TimeSpan nextAsk = TimeSpan.Zero;
        while (true)
        {
            if (ask is not null && clock.Elapsed >= nextAsk)
            {
                ask();
                nextAsk = clock.Elapsed + s_askAgain;
            }

            await frame().ConfigureAwait(true);
            if (until())
            {
                return;
            }

            (clock.Elapsed < s_limit).Should().BeTrue($"within {s_limit.TotalSeconds:0} s: {expected}");
        }
    }
}
