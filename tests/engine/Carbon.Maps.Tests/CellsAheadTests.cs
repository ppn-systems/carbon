// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Threading;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>A cell announced ahead is worked out once and off the asking thread; one nobody announced is worked out when asked for.</summary>
[Collection(GenerationAllocationGroup.Name)]
public sealed class CellsAheadTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(60);

    private readonly ProceduralWorldGenerator _generator = new(1UL);
    private readonly ConcurrentQueue<int> _finders = [];
    private readonly CellsAhead<int> _cells;

    public CellsAheadTests()
    {
        _cells = new CellsAhead<int>(new ChunkWorld2D(_generator, 32f), capacity: 64, this.Find);
    }

    [Fact]
    public void Get_AfterPrepareSettled_FindsTheCellWorkedOutElsewhere()
    {
        _cells.Prepare(3, 4);
        _cells.Prepare(3, 4);
        this.Settle();
        _finders.Should().ContainSingle("a cell is worked out once").Which.Should().Be(0, "a pool thread did it");

        _cells.Get(3, 4).Should().Be(304);

        _finders.Should().ContainSingle("it was there already");
    }

    [Fact]
    public void Get_WithoutPrepare_WorksTheCellOutHereOnce()
    {
        int first = -1;
        int second = -1;
        Thread asking = new(() =>
        {
            first = _cells.Get(5, 6);
            second = _cells.Get(5, 6);
        });
        asking.Start();
        asking.Join();

        (first, second).Should().Be((506, 506));
        _finders.Should().Equal(asking.ManagedThreadId);
    }

    [Fact]
    public void Get_AfterTheWorkersStopped_StillAnswers()
    {
        _generator.StopBackgroundBuilds(s_timeout).Should().BeTrue();

        _cells.Prepare(7, 8);
        this.Settle();
        _finders.Should().BeEmpty("a stopped worker takes no more work");

        _cells.Get(7, 8).Should().Be(708);
    }

    [Fact]
    public void Prepare_ACellThatIsThere_AllocatesNothing()
    {
        _cells.Prepare(1, 2);
        this.Settle();

        AllocationResult window = AllocationProbe.Measure(iterations: 1000, warmupIterations: 1000, _ => _cells.Prepare(1, 2));

        window.Bytes.Should().Be(0);
    }

    // Zero for a pool thread, whose id could be that of a thread that asked before.
    private int Find(int x, int y)
    {
        _finders.Enqueue(Thread.CurrentThread.IsThreadPoolThread ? 0 : Environment.CurrentManagedThreadId);
        return (x * 100) + y;
    }

    private void Settle() =>
        SpinWait.SpinUntil(() => _generator.Sites.IsIdle, s_timeout).Should().BeTrue("the background work settles");
}
