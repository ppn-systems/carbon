// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Networking.World;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Chunks stream in over frames behind a border crossing, and the ones near the player are never missing.</summary>
public sealed class ChunkRingStreamerTests
{
    private const float ChunkSpan = 32f * 32f;

    private readonly ChunkWorld2D _world = new(new ProceduralWorldGenerator(1337UL));
    private readonly ChunkRingStreamer _ring = new();

    [Theory]
    [InlineData(1, 0, 9)]
    [InlineData(1, 1, 17)]
    public void Follow_CrossingABorder_LoadsOneNewChunkAFrameNearestFirst(int stepX, int stepY, int newChunks)
    {
        _ring.Recentre(_world, Centre(0, 0));
        Vector2 position = Centre(stepX, stepY);
        int before = _world.Chunks.ActiveCount;
        float previous = 0f;

        for (int frame = 0; frame < newChunks; frame++)
        {
            int loaded = _world.Chunks.ActiveCount;
            _ring.Follow(_world, position).Should().Be(frame == 0);

            (_world.Chunks.ActiveCount - loaded).Should().Be(1, "frame {0}", frame);
            float nearestMissing = this.NearestMissing(stepX, stepY, position);
            nearestMissing.Should().BeGreaterThanOrEqualTo(previous);
            previous = nearestMissing;
            this.AllLoaded(stepX, stepY, ChunkRingStreamer.RequiredRadius).Should().BeTrue();
        }

        this.AllLoaded(stepX, stepY, ChunkRingStreamer.LoadRadius).Should().BeTrue();
        _world.Chunks.ActiveCount.Should().Be(before + newChunks);
    }

    [Fact]
    public void Follow_CrossingBordersEveryFrame_KeepsTheRequiredRadiusLoaded()
    {
        _ring.Recentre(_world, Centre(0, 0));

        for (int step = 1; step <= 6; step++)
        {
            _ = _ring.Follow(_world, Centre(step, step));

            this.AllLoaded(step, step, ChunkRingStreamer.RequiredRadius).Should().BeTrue("step {0}", step);
        }
    }

    [Fact]
    public void Follow_Teleport_LoadsTheWholeLoadRadiusInTheSameFrame()
    {
        _ring.Recentre(_world, Centre(0, 0));

        _ = _ring.Follow(_world, Centre(40, -25));

        this.AllLoaded(40, -25, ChunkRingStreamer.LoadRadius).Should().BeTrue();
    }

    [Fact]
    public void Follow_NewWorld_LoadsTheWholeLoadRadiusInTheSameFrame()
    {
        _ring.Recentre(new ChunkWorld2D(new ProceduralWorldGenerator(7UL)), Centre(0, 0));

        _ = _ring.Follow(_world, Centre(0, 0));

        this.AllLoaded(0, 0, ChunkRingStreamer.LoadRadius).Should().BeTrue();
    }

    private static Vector2 Centre(int chunkX, int chunkY) => new((chunkX + 0.5f) * ChunkSpan, (chunkY + 0.5f) * ChunkSpan);

    private bool AllLoaded(int centreX, int centreY, int radius)
    {
        for (int y = centreY - radius; y <= centreY + radius; y++)
        {
            for (int x = centreX - radius; x <= centreX + radius; x++)
            {
                if (!_world.Chunks.TryGet(x, y, out Chunk2D? _))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private float NearestMissing(int centreX, int centreY, Vector2 position)
    {
        float nearest = float.MaxValue;
        for (int y = centreY - ChunkRingStreamer.LoadRadius; y <= centreY + ChunkRingStreamer.LoadRadius; y++)
        {
            for (int x = centreX - ChunkRingStreamer.LoadRadius; x <= centreX + ChunkRingStreamer.LoadRadius; x++)
            {
                if (!_world.Chunks.TryGet(x, y, out Chunk2D? _))
                {
                    nearest = float.Min(nearest, Vector2.DistanceSquared(position, Centre(x, y)));
                }
            }
        }

        return nearest;
    }
}
