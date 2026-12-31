// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Minimap.Exploration;
using Carbon.Desktop.Hud.Minimap.Land;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Desktop.Hud.Minimap.WorldMap.Painters;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>When a slot of the World Map's atlas is uploaded again (prompt 284 D1 and its budget).</summary>
public sealed class WorldMapAtlasSlotsTests
{
    private readonly ExploredChunks _chunks = new(new MapChanges());
    private readonly ExploredMapData _map = new();
    private readonly Sink _sink = new();
    private readonly WorldMapAtlasSlots _slots = new();
    private readonly object _world = new();

    public WorldMapAtlasSlotsTests() => _chunks.Start(_map, savedComing: false);

    [Fact]
    public void Prepare_NothingChanged_UploadsNothingAgain()
    {
        this.Explore(0, 0);

        this.Prepare().Should().Be(1);
        this.Prepare().Should().Be(0);
    }

    [Fact]
    public void Prepare_ChunkBakedAgain_UploadsItAgain()
    {
        this.Explore(0, 0);
        _ = this.Prepare();

        this.Explore(0, 0, bakeVersion: 2);

        this.Prepare().Should().Be(1);
    }

    [Fact]
    public void Prepare_NeighbourBecomesExplored_UploadsBothAgain()
    {
        this.Explore(0, 0);
        _ = this.Prepare();

        this.Explore(1, 0);

        this.Prepare().Should().Be(2, "the newcomer and the chunk whose ragged edge it takes away");
    }

    [Fact]
    public void Prepare_AnotherWorld_UploadsEverythingAgain()
    {
        this.Explore(0, 0);
        _ = this.Prepare();

        _slots.Prepare(_chunks, new object(), View(), _sink).Should().Be(1);
    }

    [Fact]
    public void Prepare_ManyChunks_StopsAtTheBudgetAndStartsAtTheMiddle()
    {
        for (int cy = -3; cy <= 3; cy++)
        {
            for (int cx = -4; cx <= 4; cx++)
            {
                this.Explore(cx, cy);
            }
        }

        this.Prepare().Should().Be(WorldMapAtlasSlots.MaxUploadsPerFrame);

        _sink.Slots[0].Should().Be((0, 0));
        _sink.Slots.GetRange(1, 8).Should().OnlyContain(s => IsBesideTheMiddle(s), "the first ring round the middle comes next");
    }

    [Fact]
    public void Prepare_AChunkWithAMissingNeighbour_UploadsItsPictureWithTheRaggedEdgeThere()
    {
        byte[] ground = new byte[ExploredChunkSnapshot.PixelByteCount];
        Array.Fill(ground, (byte)200);
        byte[] biomes = new byte[ExploredChunkSnapshot.BiomeByteCount];
        Array.Fill(biomes, (byte)BiomeKind.BeachSand);
        _map.Chunks[Chunk2D.PackKey(0, 0)] = new ExploredChunkSnapshot(0, 0, ground, biomes) { BakeVersion = 1 };
        foreach ((int x, int y) in new[] { (-1, -1), (0, -1), (1, -1), (-1, 0), (-1, 1), (0, 1), (1, 1) })
        {
            this.Explore(x, y);
        }

        _ = this.Prepare();

        byte[] expected = new byte[ChunkPicture.PixelByteCount];
        ChunkPicture.Compose(new ChunkGround(ground, biomes, 0, 0, ExploredNeighbours.All & ~ExploredNeighbours.East), expected);
        byte[] uploaded = _sink.Pictures[(0, 0)];
        uploaded.Should().Equal(expected);
        uploaded[(((16 * Chunk2D.Size) + Chunk2D.Size - 1) * 4) + 3].Should().Be(0, "the east column lies under the unexplored");
        uploaded[(16 * Chunk2D.Size * 4) + 3].Should().NotBe(0);
    }

    private static bool IsBesideTheMiddle((int X, int Y) slot)
    {
        static int Signed(int v) => v > WorldMapAtlasSlots.RingSize / 2 ? v - WorldMapAtlasSlots.RingSize : v;
        return Math.Abs(Signed(slot.X)) <= 1 && Math.Abs(Signed(slot.Y)) <= 1;
    }

    private static WorldMapView View() => new(16f, 16f, 140f, new RectangleF(0f, 0f, 800f, 400f));

    private int Prepare() => _slots.Prepare(_chunks, _world, View(), _sink);

    private void Explore(int chunkX, int chunkY, int bakeVersion = 1)
    {
        ExploredChunkSnapshot snapshot = new(chunkX, chunkY, new byte[ExploredChunkSnapshot.PixelByteCount], new byte[ExploredChunkSnapshot.BiomeByteCount])
        {
            BakeVersion = bakeVersion,
        };
        _map.Chunks[Chunk2D.PackKey(chunkX, chunkY)] = snapshot;
    }

    private sealed class Sink : IMinimapTextureSink
    {
        public List<(int X, int Y)> Slots { get; } = [];

        public Dictionary<(int X, int Y), byte[]> Pictures { get; } = [];

        public void UploadChunk(int slotX, int slotY, ReadOnlySpan<byte> rgba)
        {
            this.Slots.Add((slotX, slotY));
            this.Pictures[(slotX, slotY)] = rgba.ToArray();
        }
    }
}
