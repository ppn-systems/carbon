// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.App.Rendering.World.Terrain;
using Carbon.App.Rendering.World.Terrain.Baking;
using Carbon.Maps.Data;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The order and the budget of the chunk bakes, with no graphics device: chunks are keys, a bake takes the time the test
/// gives it, and the clock is moved by hand.
/// </summary>
public sealed class ChunkBakeQueueTests
{
    private static readonly TimeSpan s_slow = TimeSpan.FromMilliseconds(3);
    private static readonly ChunkRange s_view = new(0, 0, 1, 1);

    private readonly ManualClock _clock = new();
    private readonly HashSet<long> _meshes = [];
    private readonly HashSet<long> _unloaded = [];
    private readonly ChunkBakeQueue _queue;

    public ChunkBakeQueueTests() =>
        _queue = new ChunkBakeQueue(_clock, _meshes.Contains, key => !_unloaded.Contains(key));

    [Fact]
    public void Plan_NothingBaked_BakesEveryChunkInViewWhateverTheBudget()
    {
        List<ChunkBake> baked = this.Frame(s_view, s_slow);

        baked.Should().Equal(Missing(0, 0), Missing(0, 1), Missing(1, 0), Missing(1, 1));
    }

    [Fact]
    public void Plan_FramesPass_BakesTheRingAheadOneChunkPerSlowFrame()
    {
        this.Frame(s_view, s_slow);

        List<ChunkBake> next = this.Frame(s_view, s_slow);

        next.Should().ContainSingle().Which.Reason.Should().Be(ChunkBakeReason.Ahead);
    }

    [Fact]
    public void Plan_CheapBakes_FillTheFrameUntilTheBudgetIsSpent()
    {
        this.Frame(s_view, s_slow);

        List<ChunkBake> next = this.Frame(s_view, TimeSpan.FromMilliseconds(0.9));

        next.Should().HaveCount(3, "0.9, 1.8 ms are within the budget of 2 ms and the third bake starts inside it");
    }

    [Fact]
    public void TryTake_OnlyABakeNobodySeesYet_CanWait()
    {
        _queue.Plan(in s_view);

        _queue.TryTake(out _).Should().BeTrue();
        _queue.CanWait.Should().BeFalse("a chunk in view without a mesh is baked at once");

        this.Settle(s_view);
        this.Frame(new ChunkRange(0, 1, 1, 2), s_slow);
        _queue.CanWait.Should().BeTrue("the ring ahead has time");
    }

    [Fact]
    public void Plan_ARowComesIntoView_ItWasBakedBefore()
    {
        this.Settle(s_view);

        List<ChunkBake> moved = this.Frame(new ChunkRange(0, 1, 1, 2), s_slow);

        moved.Should().OnlyContain(bake => bake.Reason == ChunkBakeReason.Ahead);
    }

    [Fact]
    public void Plan_TheViewMovesEast_BakesTheColumnAheadFirst()
    {
        // A view two chunks wide whose middle has just moved a little east of where it was.
        this.Settle(new ChunkRange(0, 0, 1, 1));
        _meshes.Clear();
        this.Frame(new ChunkRange(0, 0, 1, 1), s_slow);
        ChunkRange east = new(1, 0, 2, 1);

        List<ChunkBake> baked = this.Frame(east, s_slow);

        // The column x = 2 is missing and in view; then the ring, its eastern side first.
        List<ChunkBake> ahead = this.Frame(east, s_slow);
        ahead.Should().ContainSingle();
        Chunk2D.UnpackKey(ahead[0].Key).X.Should().Be(3);
        baked.Should().OnlyContain(bake => Chunk2D.UnpackKey(bake.Key).X == 2);
    }

    [Fact]
    public void Changed_TwiceBeforeTheFrame_BakesTheChunkOnce()
    {
        this.Settle(s_view);
        _queue.Changed(0, 0);
        _queue.Changed(0, 0);

        this.Frame(s_view, s_slow).Should().Equal(Stale(0, 0));
        this.Frame(s_view, s_slow).Should().BeEmpty();
    }

    [Fact]
    public void Changed_InView_IsBakedInTheNextFrameAndItsNeighboursFollowWithinTheBudget()
    {
        this.Settle(s_view);
        _queue.Outdated(0, 0);
        _queue.Outdated(1, 0);
        _queue.Changed(1, 1);

        this.Frame(s_view, s_slow).Should().Equal([Stale(1, 1)], "the chunk whose tile changed goes first, though it sorts last");
        this.Frame(s_view, s_slow).Should().Equal(Stale(0, 0));
        this.Frame(s_view, s_slow).Should().Equal(Stale(1, 0));
    }

    [Fact]
    public void Outdated_InViewForHalfASecond_IsBakedWhateverTheBudget()
    {
        this.Settle(s_view);
        _queue.Outdated(0, 0);
        _queue.Outdated(1, 0);
        _queue.Outdated(0, 1);
        _clock.Advance(ChunkBakeQueue.LongestStale);

        this.Frame(s_view, s_slow).Should().Equal(Stale(0, 0), Stale(0, 1), Stale(1, 0));
    }

    [Fact]
    public void Outdated_BeforeAHalfSecondAndSeen_ComesBeforeTheChunksAhead()
    {
        this.Frame(s_view, s_slow);
        _queue.Outdated(1, 1);

        this.Frame(s_view, s_slow).Should().Equal(Stale(1, 1));
    }

    [Fact]
    public void Changed_NextToAChunkNotLoaded_BakesTheSeenOneAndNeverTheOthers()
    {
        this.Settle(s_view);
        _unloaded.Add(Chunk2D.PackKey(2, 0));
        _queue.Changed(1, 0);
        _queue.Changed(2, 0);
        _queue.Changed(2, -1);

        List<ChunkBake> baked = this.Settle(s_view);

        baked.Should().Equal(Stale(1, 0));
    }

    [Fact]
    public void Plan_AChunkWhoseNeighbourIsNotLoaded_IsNotBakedAhead()
    {
        _unloaded.Add(Chunk2D.PackKey(3, 0));

        List<ChunkBake> baked = this.Settle(s_view);

        baked.Should().NotContain(bake => Chunk2D.UnpackKey(bake.Key).X == 2 && Math.Abs(Chunk2D.UnpackKey(bake.Key).Y) <= 1);
        baked.Should().Contain(Ahead(-1, 0));
    }

    [Fact]
    public void Plan_AfterATeleport_BakesEveryChunkInViewAtOnce()
    {
        this.Settle(s_view);

        List<ChunkBake> baked = this.Frame(new ChunkRange(40, 40, 41, 41), s_slow);

        baked.Should().Equal(Missing(40, 40), Missing(40, 41), Missing(41, 40), Missing(41, 41));
    }

    [Fact]
    public void Forget_AnEvictedChunk_IsMissingWhenItIsSeenAgain()
    {
        this.Settle(s_view);
        _queue.Changed(0, 0);
        _meshes.Remove(Chunk2D.PackKey(0, 0));
        _queue.Forget(Chunk2D.PackKey(0, 0));

        this.Frame(s_view, s_slow).Should().Equal(Missing(0, 0));
    }

    [Fact]
    public void Plan_AChunkUnloadedWhileItWaits_IsNotBaked()
    {
        this.Frame(s_view, s_slow);
        _unloaded.Add(Chunk2D.PackKey(2, 0));
        _unloaded.Add(Chunk2D.PackKey(0, 0));
        _queue.Changed(0, 0);

        this.Settle(s_view).Should().NotContain(bake => bake.Key == Chunk2D.PackKey(2, 0) || bake.Key == Chunk2D.PackKey(0, 0));
    }

    [Fact]
    public void Plan_SteadyFrames_AllocateNothing()
    {
        this.Settle(s_view);

        AllocationResult result = AllocationProbe.Measure(200, 50, _ =>
        {
            _queue.Plan(s_view);
            _queue.TryTake(out ChunkBake _);
        });

        result.Bytes.Should().Be(0, result.ToString());
    }

    private static ChunkBake Missing(int x, int y) => new(Chunk2D.PackKey(x, y), ChunkBakeReason.Missing);

    private static ChunkBake Ahead(int x, int y) => new(Chunk2D.PackKey(x, y), ChunkBakeReason.Ahead);

    private static ChunkBake Stale(int x, int y) => new(Chunk2D.PackKey(x, y), ChunkBakeReason.Stale);

    // One frame as the renderer runs it: plan, then bake what is given, each bake taking its time.
    private List<ChunkBake> Frame(in ChunkRange view, TimeSpan bakeTime)
    {
        List<ChunkBake> baked = [];
        _queue.Plan(in view);
        while (_queue.TryTake(out ChunkBake bake))
        {
            _clock.Advance(bakeTime);
            _meshes.Add(bake.Key);
            _queue.Forget(bake.Key);
            baked.Add(bake);
        }

        _clock.Advance(TimeSpan.FromMilliseconds(1));
        return baked;
    }

    // Frames until nothing is left to bake; a few are enough for the small ring of a test.
    private List<ChunkBake> Settle(in ChunkRange view)
    {
        List<ChunkBake> baked = [];
        for (int frame = 0; frame < 40; frame++)
        {
            baked.AddRange(this.Frame(in view, s_slow));
        }

        return baked;
    }
}
