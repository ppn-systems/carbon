// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Economy.Config;
using Carbon.Items.Containers;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Carbon.Economy.Loot;

namespace Carbon.Host.Tests;

/// <summary>What a wall hides stays where it is: by order, by walking past and for a fetching pet (ADR-139).</summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class GroundLootWallTests
{
    private const float Tile = 32f;
    private const uint Loot = 1U;

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 3)]
    public void Order_ForAStackBehindAWall_TakesNothing(bool open, int taken)
    {
        PetWorldFixture f = new();
        (int x, int y) = TileOfHero(f);
        Vector2 at = CentreOf(x, y);
        f.MoveHero(at);
        if (!open)
        {
            WallColumn(f, x + 1, y);
        }

        ulong loot = Drop(f, at + new Vector2(2f * Tile, 0f));
        int before = f.Hero.Inventory.CountItem(Loot);

        _ = f.World.EnqueuePickupLoot(PetWorldFixture.Conn, loot);
        f.Step(1);

        (f.Hero.Inventory.CountItem(Loot) - before).Should().Be(taken);
        f.World.LyingLoot.Count.Should().Be(open ? 0 : 1);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 3)]
    public void WalkingPast_AStackBehindAWall_TakesNothing(bool open, int taken)
    {
        PetWorldFixture f = new();
        (int x, int y) = TileOfHero(f);
        Vector2 corner = new((x + 1) * Tile, (y + 1) * Tile);
        f.MoveHero(corner + new Vector2(-14f, -14f));
        if (!open)
        {
            Wall(f, x + 1, y);
            Wall(f, x, y + 1);
        }

        int before = f.Hero.Inventory.CountItem(Loot);
        _ = Drop(f, corner + new Vector2(6f, 9f));

        f.Step(PetWorldFixture.TickRate);

        (f.Hero.Inventory.CountItem(Loot) - before).Should().Be(taken);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 3)]
    public void FetchingPet_LeavesAStackBehindAWall(bool open, int taken)
    {
        PetWorldFixture f = new();
        (int x, int y) = TileOfHero(f);
        Vector2 at = CentreOf(x, y);
        f.MoveHero(at);
        _ = f.GivePet();
        if (!open)
        {
            WallColumn(f, x + 1, y);
        }

        int before = f.Hero.Inventory.CountItem(Loot);
        _ = Drop(f, at + new Vector2(2f * Tile, 0f));

        f.Step(3 * PetWorldFixture.TickRate);

        (f.Hero.Inventory.CountItem(Loot) - before).Should().Be(taken);
    }

    [Fact]
    public void Order_ForAStackOnASolidTileBesideTheHero_TakesIt()
    {
        PetWorldFixture f = new();
        (int x, int y) = TileOfHero(f);
        f.MoveHero(CentreOf(x, y));
        Wall(f, x + 1, y);
        ulong loot = Drop(f, CentreOf(x + 1, y));
        int before = f.Hero.Inventory.CountItem(Loot);

        _ = f.World.EnqueuePickupLoot(PetWorldFixture.Conn, loot);
        f.Step(1);

        (f.Hero.Inventory.CountItem(Loot) - before).Should().Be(3);
    }

    // Death gold is thrown 10 to 30 units, so a pile can come to rest inside rock or the sky's void.
    [Fact]
    public void Order_ForAPileJustInsideRock_TakesIt()
    {
        PetWorldFixture f = new();
        (int x, int y) = TileOfHero(f);
        Level(f, x, y);
        Lay(f, x + 1, y, new MapTile(BiomeKind.AlpinePeaks, 0.5f, 0.5f, 0.5f, IsSolid: true, Variant: 0));
        f.MoveHero(CentreOf(x, y));

        Order(f, new Vector2(((x + 1) * Tile) + 6f, CentreOf(x, y).Y)).Should().Be(3);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 3)]
    public void Order_FromASwimmer_TakesAcrossOpenWaterAndNotThroughAWall(bool open, int taken)
    {
        PetWorldFixture f = new();
        (int x, int y) = TileOfHero(f);
        Level(f, x, y);
        Flood(f, x - 1, x + 4, y);
        f.MoveHero(CentreOf(x, y));
        if (!open)
        {
            WallColumn(f, x + 1, y);
        }

        Order(f, CentreOf(x, y) + new Vector2(48f, 0f)).Should().Be(taken);
    }

    [Fact]
    public void Order_FromTheShore_TakesWhatLiesOnDeepWater()
    {
        PetWorldFixture f = new();
        (int x, int y) = TileOfHero(f);
        Level(f, x, y);
        Flood(f, x + 1, x + 4, y);
        f.MoveHero(CentreOf(x, y));

        Order(f, CentreOf(x, y) + new Vector2(40f, 0f)).Should().Be(3);
    }

    // What the hero gets by ordering the pickup of a stack at that point.
    private static int Order(PetWorldFixture f, Vector2 at)
    {
        ulong loot = Drop(f, at);
        int before = f.Hero.Inventory.CountItem(Loot);
        _ = f.World.EnqueuePickupLoot(PetWorldFixture.Conn, loot);
        f.Step(1);
        return f.Hero.Inventory.CountItem(Loot) - before;
    }

    // Flat bare ground around the tile, so that only what a test lays stands in the way.
    private static void Level(PetWorldFixture f, int centreX, int centreY)
    {
        for (int x = centreX - 4; x <= centreX + 5; x++)
        {
            for (int y = centreY - 5; y <= centreY + 5; y++)
            {
                _ = f.World.Chunks.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y)).Props.RemoveAll(static _ => true);
                Lay(f, x, y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, IsSolid: false, Variant: 0));
            }
        }
    }

    private static void Flood(PetWorldFixture f, int fromX, int toX, int centreY)
    {
        MapTile deep = new(
            BiomeKind.DeepOcean, WaterDepth.ToElevation(0.2f), 0.5f, 0.85f, BiomeProperties.Get(BiomeKind.DeepOcean).IsSolid, Variant: 0);
        for (int x = fromX; x <= toX; x++)
        {
            for (int y = centreY - 5; y <= centreY + 5; y++)
            {
                Lay(f, x, y, deep);
            }
        }
    }

    private static void Lay(PetWorldFixture f, int x, int y, MapTile tile) => f.World.Chunks.LayTile(x, y, tile);

    private static (int X, int Y) TileOfHero(PetWorldFixture f)
    {
        Vector2 at = f.Position(f.Hero.Entity);
        return ((int)MathF.Floor(at.X / Tile), (int)MathF.Floor(at.Y / Tile));
    }

    private static Vector2 CentreOf(int x, int y) => new((x + 0.5f) * Tile, (y + 0.5f) * Tile);

    private static void Wall(PetWorldFixture f, int x, int y) => f.World.Chunks.Buildings.ForcePlaceStructure(x, y, StructureKind.StoneWall);

    private static void WallColumn(PetWorldFixture f, int x, int y)
    {
        for (int dy = -4; dy <= 4; dy++)
        {
            Wall(f, x, y + dy);
        }
    }

    // A stack of the hero's own, as a kill leaves it.
    private static ulong Drop(PetWorldFixture f, Vector2 at)
    {
        ItemSlot stack = new(Loot, 3);
        PlayerState hero = f.Hero;
        LootClaim claim = LootClaim.ForKill(
            new GroundLootConfig(), hero.SourceCharacter.Id, hero.Session.PlayerNetworkId, f.World.CurrentTick, PetWorldFixture.TickRate);
        f.World.GroundLoot.SpawnClaimed(at, in stack, in claim);
        return WorldProbe.GroundStackIds(f.World).Should().ContainSingle().Subject;
    }
}
