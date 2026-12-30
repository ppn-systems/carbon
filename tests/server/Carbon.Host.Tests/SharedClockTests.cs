// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class SharedClockTests
{
    private const int Threads = 4;
    private const int StepsPerThread = 100_000;

    private static readonly TimeSpan s_step = TimeSpan.FromMilliseconds(1);

    [Fact]
    public void Advance_FromSeveralThreadsOnTimerClock_AddsEveryStep()
    {
        TimerClock clock = new(ManualClock.DefaultStart);

        OnSeveralThreads(() => clock.Advance(s_step));

        clock.GetUtcNow().Should().Be(ManualClock.DefaultStart + (s_step * (Threads * StepsPerThread)));
    }

    [Fact]
    public void CreateTimer_FromSeveralThreadsOnSkippingClock_AddsEveryWait()
    {
        SkippingClock clock = new(ManualClock.DefaultStart);

        OnSeveralThreads(() => clock.CreateTimer(static _ => { }, null, s_step, Timeout.InfiniteTimeSpan).Dispose());

        clock.GetUtcNow().Should().Be(ManualClock.DefaultStart + (s_step * (Threads * StepsPerThread)));
    }

    [Fact]
    public void Advance_ATimerCallbackThatWaitsForAThreadReadingTheClock_DoesNotDeadlock()
    {
        TimerClock clock = new(ManualClock.DefaultStart);
        bool read = false;
        using ITimer timer = clock.CreateTimer(
            _ =>
            {
                Thread reader = new(() => clock.GetUtcNow()) { IsBackground = true };
                reader.Start();
                read = reader.Join(TimeSpan.FromSeconds(30));
            },
            null,
            s_step,
            Timeout.InfiniteTimeSpan);

        clock.Advance(s_step);

        read.Should().BeTrue("the clock runs its callbacks outside its lock");
    }

    private static void OnSeveralThreads(Action step)
    {
        using Barrier start = new(Threads);
        Thread[] threads = new Thread[Threads];
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i] = new Thread(() =>
            {
                start.SignalAndWait();
                for (int n = 0; n < StepsPerThread; n++)
                {
                    step();
                }
            });
            threads[i].Start();
        }

        foreach (Thread thread in threads)
        {
            thread.Join();
        }
    }
}
