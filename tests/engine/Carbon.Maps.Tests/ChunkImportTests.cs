// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>
/// A change imported into a resident chunk (prompt 400): nothing is generated again, the chunk ends equal to one freshly
/// made with the same change, and who still reads the old one sees it as it was.
/// </summary>
public sealed class ChunkImportTests
{
    private const ulong Seed = 1337UL;
    private const int Tiles = Chunk2D.Size * Chunk2D.Size;

    // A chunk with a point of interest, props to fell and room to plant.
    private static readonly (int X, int Y) s_at = FindChunk();

    [Fact]
    public void ImportDelta_FelledPlantedAndBuiltOn_EqualsAFreshChunk()
    {
        ChunkDelta change = Change(FelledPlantedAndBuilt);
        ChunkWorld2D world = NewWorld();
        _ = world.Chunks.GetOrCreate(s_at.X, s_at.Y);

        world.ImportDelta(change).Should().BeTrue();

        ShouldEqualAFreshOne(world, Copy(change));
    }

    [Fact]
    public void ImportDelta_TakingBackWhatAnOlderOneDid_EqualsAFreshChunk()
    {
        ChunkWorld2D world = NewWorld();
        _ = world.Chunks.GetOrCreate(s_at.X, s_at.Y);
        world.ImportDelta(Change(FelledPlantedAndBuilt)).Should().BeTrue();
        ChunkDelta regrown = Change(FellOneOther);

        world.ImportDelta(regrown).Should().BeTrue();

        ShouldEqualAFreshOne(world, Copy(regrown));
    }

    [Fact]
    public void ImportDelta_IntoAChunkMadeWithAChange_EqualsAFreshChunk()
    {
        ChunkWorld2D world = NewWorld();
        world.ImportDelta(Change(FelledPlantedAndBuilt)).Should().BeTrue();
        _ = world.Chunks.GetOrCreate(s_at.X, s_at.Y);
        ChunkDelta empty = new(s_at.X, s_at.Y);

        world.ImportDelta(empty).Should().BeTrue();

        ShouldEqualAFreshOne(world, new ChunkDelta(s_at.X, s_at.Y));
    }

    [Fact]
    public void ImportDelta_AfterAnEditInPlace_EqualsAFreshChunk()
    {
        ChunkWorld2D world = NewWorld();
        Chunk2D chunk = world.Chunks.GetOrCreate(s_at.X, s_at.Y);
        MapProp target = Destructible(chunk).First();
        int x = (s_at.X * Chunk2D.Size) + target.LocalTileX;
        int y = (s_at.Y * Chunk2D.Size) + target.LocalTileY;
        world.PropEdits.Strikes.TryDamagePropAt(x, y, float.MaxValue, byte.MaxValue, respawnAtTick: 0UL, out _).Should().BeTrue();

        world.ImportDelta(new ChunkDelta(s_at.X, s_at.Y)).Should().BeTrue();

        ShouldEqualAFreshOne(world, new ChunkDelta(s_at.X, s_at.Y));
    }

    [Fact]
    public void ImportDelta_ResidentChunk_ReplacesItAndLeavesTheOldOneAsItWas()
    {
        ChunkWorld2D world = NewWorld();
        world.ImportDelta(Change(FellOneOther)).Should().BeTrue();
        Chunk2D read = world.Chunks.GetOrCreate(s_at.X, s_at.Y);
        MapProp[] before = [.. read.Props];
        MapTile[] ground = Ground(read);

        world.ImportDelta(Change(FelledPlantedAndBuilt)).Should().BeTrue();

        world.Chunks.TryGet(s_at.X, s_at.Y, out Chunk2D? now).Should().BeTrue();
        now.Should().NotBeSameAs(read);
        read.Props.Should().Equal(before);
        Ground(read).Should().Equal(ground);
    }

    [Fact]
    public void ImportDelta_ResidentChunk_GeneratesNothing()
    {
        CountingGenerator generator = new(new ProceduralWorldGenerator(Seed));
        ChunkWorld2D world = new(generator);
        _ = world.Chunks.GetOrCreate(s_at.X, s_at.Y);
        int made = generator.Made;

        world.ImportDelta(Change(FelledPlantedAndBuilt)).Should().BeTrue();

        generator.Made.Should().Be(made);
    }

    private static ChunkWorld2D NewWorld() => new(new ProceduralWorldGenerator(Seed));

    private static IEnumerable<MapProp> Destructible(Chunk2D chunk) =>
        chunk.Props.Where(static p => p.Destructibility.IsDestructible && !p.Destructibility.IsDestroyed);

    // The change as a world that did it records it.
    private static ChunkDelta Change(System.Action<ChunkWorld2D> act)
    {
        ChunkWorld2D world = NewWorld();
        _ = world.Chunks.GetOrCreate(s_at.X, s_at.Y);
        act(world);
        world.TryGetDelta(s_at.X, s_at.Y, out ChunkDelta? delta).Should().BeTrue();
        return Copy(delta!);
    }

    private static ChunkDelta Copy(ChunkDelta delta) =>
        ChunkDelta.Deserialize(delta.Serialize(0UL), 0UL, StructureCatalog.LoadEmbedded());

    private static void Fell(ChunkWorld2D world, in MapProp prop) =>
        world.PropEdits.Strikes.TryDamagePropAt(
            (s_at.X * Chunk2D.Size) + prop.LocalTileX, (s_at.Y * Chunk2D.Size) + prop.LocalTileY,
            float.MaxValue, byte.MaxValue, respawnAtTick: 0UL, out _).Should().BeTrue();

    private static void FellOneOther(ChunkWorld2D world)
    {
        Chunk2D chunk = world.Chunks.GetOrCreate(s_at.X, s_at.Y);
        Fell(world, Destructible(chunk).Last());
    }

    private static void FelledPlantedAndBuilt(ChunkWorld2D world)
    {
        Chunk2D chunk = world.Chunks.GetOrCreate(s_at.X, s_at.Y);
        MapProp[] targets = [.. Destructible(chunk).Take(3)];
        foreach (MapProp prop in targets)
        {
            Fell(world, in prop);
        }

        world.TryGetDelta(s_at.X, s_at.Y, out ChunkDelta? delta).Should().BeTrue();
        int bare = Enumerable.Range(0, Tiles).First(i => chunk.Props.FindIndexAt(i % Chunk2D.Size, i / Chunk2D.Size) < 0);
        delta!.Props.SetPlanted(bare % Chunk2D.Size, bare / Chunk2D.Size, MapPropKind.OakTree);

        // A wall on a prop that stands takes it; one on open ground beside.
        MapProp under = Destructible(world.Chunks.GetOrCreate(s_at.X, s_at.Y)).Skip(1).First();
        world.Buildings.ForcePlaceStructure(
            (s_at.X * Chunk2D.Size) + under.LocalTileX, (s_at.Y * Chunk2D.Size) + under.LocalTileY, StructureKind.WoodWall);
        world.Buildings.ForcePlaceStructure((s_at.X * Chunk2D.Size) + 5, (s_at.Y * Chunk2D.Size) + 5, StructureKind.WoodWall);
        world.Buildings.ForcePlaceStructure((s_at.X * Chunk2D.Size) + 6, (s_at.Y * Chunk2D.Size) + 5, StructureKind.WoodFloor);
    }

    private static MapTile[] Ground(Chunk2D chunk) =>
        [.. Enumerable.Range(0, Tiles).Select(i => chunk.GetTile(i % Chunk2D.Size, i / Chunk2D.Size))];

    // Every tile, prop and piece, and what the props' index says of every tile.
    private static void ShouldEqualAFreshOne(ChunkWorld2D world, ChunkDelta change)
    {
        ChunkWorld2D fresh = NewWorld();
        fresh.ImportDelta(change).Should().BeTrue();
        Chunk2D expected = fresh.Chunks.GetOrCreate(s_at.X, s_at.Y);
        world.Chunks.TryGet(s_at.X, s_at.Y, out Chunk2D? actual).Should().BeTrue();

        (actual!.ChunkX, actual.ChunkY).Should().Be(s_at);
        Ground(actual).Should().Equal(Ground(expected));
        actual.Props.Should().Equal(expected.Props);
        actual.PointsOfInterest.Should().Equal(expected.PointsOfInterest);
        for (int i = 0; i < Tiles; i++)
        {
            int x = i % Chunk2D.Size;
            int y = i / Chunk2D.Size;
            actual.Props.FindIndexAt(x, y).Should().Be(expected.Props.FindIndexAt(x, y), $"of the prop on {x}, {y}");
            actual.Props.HasSolidAt(x, y).Should().Be(expected.Props.HasSolidAt(x, y), $"of {x}, {y} being solid");
            actual.Props.HasActiveAt(x, y).Should().Be(expected.Props.HasActiveAt(x, y), $"of {x}, {y} being taken");

            int wx = (s_at.X * Chunk2D.Size) + x;
            int wy = (s_at.Y * Chunk2D.Size) + y;
            _ = fresh.Buildings.TryGetStructure(wx, wy, out StructureTile piece);
            _ = world.Buildings.TryGetStructure(wx, wy, out StructureTile held);
            held.Should().Be(piece, $"of the piece on {x}, {y}");
        }
    }

    private sealed class CountingGenerator(IWorldGenerator inner) : IWorldGenerator
    {
        public int Made { get; private set; }

        public ulong Seed => inner.Seed;

        public WorldGenerationConfig Settings => inner.Settings;

        public StructureCatalog Structures => inner.Structures;

        public PointOfInterestResolver? Landmarks => inner.Landmarks;

        public CaveEntranceResolver? Caves => inner.Caves;

        public StructureKind CavePortalKind => inner.CavePortalKind;

        public (int X, int Y) SpawnTile => inner.SpawnTile;

        public void PopulateChunk(Chunk2D chunk, int chunkX, int chunkY, float? frequency = null, float? tileSize = null)
        {
            this.Made++;
            inner.PopulateChunk(chunk, chunkX, chunkY, frequency, tileSize);
        }

        public void PrewarmHydrology(int worldTileX, int worldTileY, int radiusTiles, ulong stream = 0) =>
            inner.PrewarmHydrology(worldTileX, worldTileY, radiusTiles, stream);

        public void ReleaseStream(ulong stream) => inner.ReleaseStream(stream);

        public MapTile SampleTile(int worldX, int worldY, float? frequency = null) => inner.SampleTile(worldX, worldY, frequency);

        MapTile ITileSource.SampleTile(int worldX, int worldY) => inner.SampleTile(worldX, worldY);
    }

    private static (int X, int Y) FindChunk()
    {
        ProceduralWorldGenerator generator = new(Seed);
        Chunk2D chunk = new(0, 0);
        for (int radius = 0; radius < 40; radius++)
        {
            for (int y = -radius; y <= radius; y++)
            {
                for (int x = -radius; x <= radius; x++)
                {
                    generator.PopulateChunk(chunk, x, y);
                    if (chunk.PointsOfInterest.Count > 0 && Destructible(chunk).Count() >= 8)
                    {
                        return (x, y);
                    }
                }
            }
        }

        throw new System.InvalidOperationException("No chunk with a point of interest and props near the origin.");
    }
}
