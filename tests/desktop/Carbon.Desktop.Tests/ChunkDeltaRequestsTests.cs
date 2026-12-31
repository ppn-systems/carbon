// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Networking.World.Chunks;
using Carbon.Maps.Data;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Which chunk deltas the client asks the server for (audit SA-10).</summary>
public sealed class ChunkDeltaRequestsTests
{
    [Fact]
    public void Collect_TheFirstTime_RequestsTheWholeRingOnce()
    {
        ChunkDeltaRequests requests = new();
        Span<long> keys = stackalloc long[ChunkDeltaRequests.MaxPerCollect];

        requests.Collect(10, 20, keys).Should().Be(25);
        requests.Collect(10, 20, keys).Should().Be(0, "nothing more while the player stays in the chunk");
        requests.Collect(11, 20, keys).Should().Be(5, "a step east asks only for the new column");
    }

    [Fact]
    public void Collect_InTheSameChunk_AsksNothingEvenAfterAnEmptyAnswer()
    {
        // Requests go out on a chunk change, so a forgotten empty chunk is not asked again every frame.
        ChunkDeltaRequests requests = new();
        Span<long> keys = stackalloc long[ChunkDeltaRequests.MaxPerCollect];
        _ = requests.Collect(0, 0, keys);
        requests.Completed(Chunk2D.PackKey(2, 0), ChunkRequestOutcome.NoDelta);

        requests.Collect(0, 0, keys).Should().Be(0);
    }

    [Fact]
    public void Completed_NoDelta_IsAskedAgainAtTheNextChunkChange()
    {
        // A chunk the server refused (the client's predicted position two chunks ahead, after a stall) answers with no
        // delta; it is asked again, so its buildings and edits still load once the player is really there.
        ChunkDeltaRequests requests = new();
        Span<long> keys = stackalloc long[ChunkDeltaRequests.MaxPerCollect];
        _ = requests.Collect(0, 0, keys);
        long refused = Chunk2D.PackKey(2, 0);
        requests.Completed(refused, ChunkRequestOutcome.NoDelta);

        int count = requests.Collect(1, 0, keys);

        Contains(keys, count, refused).Should().BeTrue();
    }

    [Fact]
    public void Completed_Delta_IsNotAskedAgainWhileTheChunkStaysInTheRing()
    {
        // Its later changes arrive live.
        ChunkDeltaRequests requests = new();
        Span<long> keys = stackalloc long[ChunkDeltaRequests.MaxPerCollect];
        _ = requests.Collect(0, 0, keys);
        long loaded = Chunk2D.PackKey(1, 0);
        requests.Completed(loaded, ChunkRequestOutcome.Delta);

        int count = requests.Collect(1, 0, keys);

        Contains(keys, count, loaded).Should().BeFalse();
    }

    [Fact]
    public void Completed_Delta_IsAskedAgainWithItsRevisionWhenTheChunkReturnsToTheRing()
    {
        // Far away the changes stop arriving; the revision lets the server answer only if there were any.
        ChunkDeltaRequests requests = new();
        Span<long> keys = stackalloc long[ChunkDeltaRequests.MaxPerCollect];
        _ = requests.Collect(0, 0, keys);
        long loaded = Chunk2D.PackKey(2, 0);
        requests.Received(loaded, 7);
        requests.Completed(loaded, ChunkRequestOutcome.Delta);

        _ = requests.Collect(5, 0, keys);
        int count = requests.Collect(0, 0, keys);

        Contains(keys, count, loaded).Should().BeTrue();
        requests.KnownRevision(loaded).Should().Be(7);
        requests.Reset();
        requests.KnownRevision(loaded).Should().Be(0);
    }

    [Fact]
    public void Completed_Failed_IsAskedAgainAtTheNextChunkChange()
    {
        ChunkDeltaRequests requests = new();
        Span<long> keys = stackalloc long[ChunkDeltaRequests.MaxPerCollect];
        _ = requests.Collect(0, 0, keys);
        long failed = Chunk2D.PackKey(1, 1);
        requests.Completed(failed, ChunkRequestOutcome.Failed);

        requests.Collect(0, 0, keys).Should().Be(0, "not in the same chunk");
        int count = requests.Collect(0, 1, keys);
        Contains(keys, count, failed).Should().BeTrue();
    }

    [Fact]
    public void Reset_ForgetsEveryRequest()
    {
        ChunkDeltaRequests requests = new();
        Span<long> keys = stackalloc long[ChunkDeltaRequests.MaxPerCollect];
        _ = requests.Collect(0, 0, keys);
        requests.Reset();

        requests.Collect(0, 0, keys).Should().Be(25);
    }

    [Fact]
    public void Collect_EmitsNearestChunksFirst()
    {
        ChunkDeltaRequests requests = new();
        Span<long> keys = stackalloc long[ChunkDeltaRequests.MaxPerCollect];

        int count = requests.Collect(10, 20, nowSeconds: 5.0, keys);
        count.Should().Be(25);

        (int x0, int y0) = Chunk2D.UnpackKey(keys[0]);
        (x0, y0).Should().Be((10, 20));

        for (int i = 1; i <= 8; i++)
        {
            (int cx, int cy) = Chunk2D.UnpackKey(keys[i]);
            Math.Max(Math.Abs(cx - 10), Math.Abs(cy - 20)).Should().Be(1);
        }

        for (int i = 9; i < count; i++)
        {
            (int cx, int cy) = Chunk2D.UnpackKey(keys[i]);
            Math.Max(Math.Abs(cx - 10), Math.Abs(cy - 20)).Should().Be(2);
        }
    }

    [Fact]
    public void Completed_Failed_RetriesInSameChunkAfterCooldown()
    {
        ChunkDeltaRequests requests = new();
        Span<long> keys = stackalloc long[ChunkDeltaRequests.MaxPerCollect];
        const double t0 = 10.0;
        _ = requests.Collect(0, 0, t0, keys);

        long failed = Chunk2D.PackKey(-1, 0);
        long noDelta = Chunk2D.PackKey(1, 0);
        requests.Completed(failed, ChunkRequestOutcome.Failed, t0);
        requests.Completed(noDelta, ChunkRequestOutcome.NoDelta, t0);

        requests.Collect(0, 0, t0 + 0.5, keys).Should().Be(0, "failed chunks respect the retry cooldown");

        int retryCount = requests.Collect(0, 0, t0 + ChunkDeltaRequests.FailedRetryDelaySeconds, keys);
        retryCount.Should().Be(1);
        keys[0].Should().Be(failed);

        requests.Collect(0, 0, t0 + ChunkDeltaRequests.FailedRetryDelaySeconds + 5.0, keys).Should().Be(0, "NoDelta chunks are only retried on chunk changes");
    }

    [Fact]
    public void Completed_Failed_OutsideRadius_IsNotRetriedInSameChunk()
    {
        ChunkDeltaRequests requests = new();
        Span<long> keys = stackalloc long[ChunkDeltaRequests.MaxPerCollect];
        const double t0 = 10.0;
        _ = requests.Collect(0, 0, t0, keys);

        long farChunk = Chunk2D.PackKey(-2, -2);
        requests.Completed(farChunk, ChunkRequestOutcome.Failed, t0);

        // Move far east and drain its initial batch.
        _ = requests.Collect(5, 0, t0, keys);

        requests.Collect(5, 0, t0 + ChunkDeltaRequests.FailedRetryDelaySeconds + 1.0, keys)
            .Should().Be(0, "chunks outside the current radius wait until the player comes back into range");

        int backInRange = requests.Collect(0, 0, t0 + ChunkDeltaRequests.FailedRetryDelaySeconds + 2.0, keys);
        Contains(keys, backInRange, farChunk).Should().BeTrue();
    }

    [Fact]
    public void Completed_NoDelta_AfterPlayerMovedCloserWhileInFlight_RetriesImmediatelyInCurrentChunk()
    {
        ChunkDeltaRequests requests = new();
        Span<long> keys = stackalloc long[ChunkDeltaRequests.MaxPerCollect];
        const double t0 = 10.0;

        // Initial ring at (0, 0) puts (2, 0) and (-2, 0) in flight.
        _ = requests.Collect(0, 0, t0, keys);

        long targetChunk = Chunk2D.PackKey(2, 0);
        long leftBehindChunk = Chunk2D.PackKey(-2, 0);

        // Player sprints east into (2, 0) before the in-flight request completes; (2, 0) is not re-emitted while in flight.
        int step1Count = requests.Collect(1, 0, t0 + 0.1, keys);
        Contains(keys, step1Count, targetChunk).Should().BeFalse();

        int step2Count = requests.Collect(2, 0, t0 + 0.2, keys);
        Contains(keys, step2Count, targetChunk).Should().BeFalse();

        // Both earlier requests finish with NoDelta (e.g. server refused (2,0) when player was still at (0,0)).
        requests.Completed(targetChunk, ChunkRequestOutcome.NoDelta, t0 + 0.3);
        requests.Completed(leftBehindChunk, ChunkRequestOutcome.NoDelta, t0 + 0.3);

        // Standing still in (2, 0), the in-range targetChunk is retried immediately while out-of-range leftBehindChunk is not.
        int retryCount = requests.Collect(2, 0, t0 + 0.3, keys);
        retryCount.Should().Be(1);
        keys[0].Should().Be(targetChunk);
    }

    private static bool Contains(ReadOnlySpan<long> keys, int count, long key) => keys[..count].Contains(key);
}
