// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Economy.Config;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using Xunit;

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
        f.World.GroundLoot.Count.Should().Be(open ? 0 : 1);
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
