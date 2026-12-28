// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Outposts;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>What is left of an outpost once its banner has fallen (ADR-205 D9 to D11).</summary>
public sealed class OutpostRuinTests
{
    private const int Seed = 4242;
    private const ulong Player = 77UL;

    private static readonly ProceduralWorldGenerator s_generator = new(Seed, structures: TestStructures.Shipped);

    [Fact]
    public void Layouts_OfEveryPlace_HideAChestAndHaveAFire()
    {
        foreach (OutpostSite site in Sites(120))
        {
            OutpostLayout layout = OutpostLayouts.Of(in site);

            layout.Chest.Piece.Should().Be(StructureKind.OldChest);
            layout.Pieces.ToArray().Should().Contain(spot => spot.Piece == StructureKind.Campfire);
        }
    }

    [Fact]
    public void Pieces_BeforeTheFall_AreNobodysToTakeDown_AndAfter_AnyonesForNothing()
    {
        (ChunkWorld2D world, OutpostSite site) = Stand();
        (int x, int y, StructureKind kind) = PieceOf(world, site, StructureKind.Campfire);
        ConstructionEngine engine = ConstructionEngine.ForWorld(world, TestStructures.Shipped, new BuildPermissionTable());
        BuildActor actor = new(Player, x + 1, y, 3);
        FakeInventory taken = new();

        engine.Upkeep.ApplyDeconstructionWork(actor, x, y, 10_000f, taken).Code.Should().NotBe(BuildOutcomeCode.Ok, kind.ToString());
        world.Buildings.ApplyDamage(x, y, 1f, out _).Should().BeTrue();
        engine.Upkeep.ApplyRepairWork(actor, x, y, 10_000f).Code.Should().Be(BuildOutcomeCode.ProtectedSettlement);
        (int besideX, _) = Beside(world, engine, actor, x, y);
        besideX.Should().Be(int.MinValue, "nothing is built against a held place");

        OutpostRuin.Release(world, in site);

        Beside(world, engine, actor, x, y).X.Should().NotBe(int.MinValue);
        engine.Upkeep.ApplyRepairWork(actor, x, y, 10_000f).Code.Should().NotBe(BuildOutcomeCode.ProtectedSettlement);
        engine.Upkeep.ApplyDeconstructionWork(actor, x, y, 10_000f, taken).Code.Should().Be(BuildOutcomeCode.Ok);
        world.Buildings.TryGetStructure(x, y, out _).Should().BeFalse();
        taken.CountOf("wood_log").Should().Be(0, "a freed ruin is no mine");
    }

    [Fact]
    public void Ruin_LoadedAgain_KeepsWhatWasTakenDownAndWhatWasBuilt()
    {
        (ChunkWorld2D world, OutpostSite site) = Stand();
        (int x, int y, _) = PieceOf(world, site, StructureKind.Campfire);
        OutpostRuin.Release(world, in site);
        ConstructionEngine engine = ConstructionEngine.ForWorld(world, TestStructures.Shipped, new BuildPermissionTable());
        BuildActor actor = new(Player, x + 1, y, 3);
        engine.Upkeep.ApplyDeconstructionWork(actor, x, y, 10_000f, new FakeInventory()).Code.Should().Be(BuildOutcomeCode.Ok);

        int left = Standing(world, site);

        (ChunkWorld2D again, _) = Stand(Saved(world));

        Standing(again, site).Should().Be(left, "what nobody touched stands as it did");

        again.Buildings.TryGetStructure(x, y, out _).Should().BeFalse("what was taken down is not drawn again");
        ConstructionEngine later = ConstructionEngine.ForWorld(again, TestStructures.Shipped, new BuildPermissionTable());
        later.Sites.PlaceBlueprint(actor, x, y, StructureKind.WoodWall, StructureRotation.North).IsSuccess.Should().BeTrue();
    }

    // Lays a wall on the first free tile against the piece; int.MinValue when every one is refused.
    private static (int X, int Y) Beside(ChunkWorld2D world, ConstructionEngine engine, BuildActor actor, int x, int y)
    {
        foreach ((int dx, int dy) in (ReadOnlySpan<(int, int)>)[(1, 0), (-1, 0), (0, 1), (0, -1)])
        {
            if (!world.Buildings.TryGetStructure(x + dx, y + dy, out _) && (x + dx, y + dy) != (actor.TileX, actor.TileY) &&
                engine.Sites.PlaceBlueprint(actor, x + dx, y + dy, StructureKind.WoodWall, StructureRotation.North).IsSuccess)
            {
                return (x + dx, y + dy);
            }
        }

        return (int.MinValue, int.MinValue);
    }

    private static int Standing(ChunkWorld2D world, OutpostSite site)
    {
        int count = 0;
        for (int y = -OutpostLayouts.MaxReach; y <= OutpostLayouts.MaxReach; y++)
        {
            for (int x = -OutpostLayouts.MaxReach; x <= OutpostLayouts.MaxReach; x++)
            {
                count += world.Buildings.TryGetStructure(site.TileX + x, site.TileY + y, out StructureTile tile) && tile.IsOccupied ? 1 : 0;
            }
        }

        return count;
    }

    private static IEnumerable<OutpostSite> Sites(int count) => Enumerable.Range(0, count * 4)
        .Select(cell => s_generator.Outposts.GetCell(cell % 40, cell / 40))
        .Where(site => site.Exists)
        .Take(count);

    private static IEnumerable<ChunkDelta> Saved(ChunkWorld2D world)
    {
        List<ChunkDelta> saved = [];
        foreach (ChunkDelta delta in world.Deltas)
        {
            saved.Add(ChunkDeltaCodec.Deserialize(ChunkDeltaCodec.Serialize(delta, 0UL), 0UL, TestStructures.Shipped));
        }

        return saved;
    }

    private static (ChunkWorld2D World, OutpostSite Site) Stand(IEnumerable<ChunkDelta>? saved = null)
    {
        OutpostSite site = Sites(1).First();
        ChunkWorld2D world = new(s_generator);
        foreach (ChunkDelta delta in saved ?? [])
        {
            _ = world.ImportDelta(delta);
        }

        int chunkX = Chunk2D.ToChunkCoord(site.TileX);
        int chunkY = Chunk2D.ToChunkCoord(site.TileY);
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                _ = world.Chunks.GetOrCreate(chunkX + dx, chunkY + dy);
            }
        }

        _ = new GeneratedSiteStreamer(world).EnsureAround(chunkX, chunkY, 1);
        foreach (ChunkDelta delta in saved ?? [])
        {
            _ = world.ImportDelta(delta);
        }

        return (world, site);
    }

    private static (int X, int Y, StructureKind Kind) PieceOf(ChunkWorld2D world, OutpostSite site, StructureKind kind)
    {
        foreach (OutpostSpot spot in OutpostLayouts.Of(in site).Pieces)
        {
            (int dx, int dy) = OutpostLayout.Orient(spot.X, spot.Y, site.Orientation);
            if (spot.Piece == kind && world.Buildings.TryGetStructure(site.TileX + dx, site.TileY + dy, out StructureTile tile) &&
                tile.Type == kind)
            {
                return (site.TileX + dx, site.TileY + dy, kind);
            }
        }

        throw new InvalidOperationException($"The place has no {kind}.");
    }
}
