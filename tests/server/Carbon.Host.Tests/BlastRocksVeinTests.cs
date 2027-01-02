// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Items.Containers;
using Carbon.Maps.Data;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Which ore a charge opens (ADR-228 D6): every mineral that a pick needs a tier for, up to the charge's own.</summary>
public sealed class BlastRocksVeinTests
{
    private const int Burnt = TestWorld.TickRate * 5;
    private const float Tile = 32f;

    // What no charge opens, each by a decision: starfall ore comes by the pick alone (ADR-228 D6), and an iron charge at
    // geodes would pay above the income limit; the owner decides.
    private static readonly MapPropKind[] s_leftStanding = [MapPropKind.StarfallVein, MapPropKind.GeodeBoulder];

    [Theory]
    [InlineData(MapPropKind.PearlClam, "small_charge", "black_pearl", 1)]
    [InlineData(MapPropKind.ResonantVein, "iron_charge", "resonant_shard", 2)]
    [InlineData(MapPropKind.SlagheartVein, "ember_charge", "slagheart", 2)]
    public void AVeinOfTheUnderworld_BreaksWithAChargeOfItsTier_AndItsYieldLiesThere(MapPropKind vein, string charge, string yield, int quantity)
    {
        ActionHarness h = GoneOff(charge, vein);

        Prop(h).Destructibility.IsDestroyed.Should().BeTrue();
        uint item = h.Rules.ItemCatalog.ResolveId(yield);
        h.World.LyingLoot.Entries.Where(e => e.Item.ItemId == item).Sum(e => e.Item.Quantity).Should().Be(quantity);
    }

    // No charge is weaker than the one that opens a pearl clam.
    [Theory]
    [InlineData(MapPropKind.ResonantVein, "small_charge")]
    [InlineData(MapPropKind.SlagheartVein, "iron_charge")]
    public void AVeinOfTheUnderworld_StandsAgainstAWeakerCharge(MapPropKind vein, string charge)
    {
        ActionHarness h = GoneOff(charge, vein);

        MapProp after = Prop(h);
        after.Destructibility.CurrentDurability.Should().Be(after.Destructibility.MaxDurability);
        h.World.GroundLootItemIds.Should().BeEmpty();
    }

    [Fact]
    public void AGeodeBoulder_StandsAgainstAnIronCharge()
    {
        ActionHarness h = GoneOff("iron_charge", MapPropKind.GeodeBoulder);

        MapProp after = Prop(h);
        after.Destructibility.CurrentDurability.Should().Be(after.Destructibility.MaxDurability);
        h.World.GroundLootItemIds.Should().BeEmpty();
    }

    [Fact]
    public void EveryMineralThatAPickNeedsATierFor_IsStruckByTheStrongestCharge_UnlessNamedToStand()
    {
        List<MapPropKind> standing = [];
        foreach (MapPropKind kind in Enum.GetValues<MapPropKind>())
        {
            if (kind == MapPropKind.None || MapProp.CategoryOf(kind) != PropCategory.Mineral || MapProp.BaselineDestructibility(kind).HarvestTier < 1)
            {
                continue;
            }

            MapProp after = Prop(GoneOff("ember_charge", kind));
            if (after.Destructibility.CurrentDurability == after.Destructibility.MaxDurability)
            {
                standing.Add(kind);
            }
        }

        standing.Should().BeEquivalentTo(s_leftStanding, "a new vein goes into BlastRocks, or is named here with its reason");
    }

    // The hero stands in tile (0, 0), the charge lies two along the row and the rock one further.
    private static ActionHarness GoneOff(string charge, MapPropKind kind)
    {
        ActionHarness h = new();
        for (int x = -10; x <= 10; x++)
        {
            for (int y = -10; y <= 10; y++)
            {
                _ = ChunkAt(h, x, y).Props.RemoveAll(static _ => true);
            }
        }

        h.Simulation.Entities.SetTransform(h.Player.Entity, new Transform2D(new Vector2(Tile / 2f)));
        ChunkAt(h, 3, 0).Props.Add(MapProp.Create(
            kind, new PropSite((Chunk2D.ToLocalCoord(3), 0), new Vector2(3.5f * Tile, 0.5f * Tile)), 10f, isSolid: true, default));
        h.Hold(new ItemSlot((ushort)h.Rules.ItemCatalog.ResolveId(charge), 1));

        PlayerState hero = h.Player;
        hero.PendingAttackAbility = 0;
        hero.PendingAttackAim = new Vector2(2.5f * Tile, 0.5f * Tile);
        hero.HasPendingAttack = true;
        _ = h.Attack();
        hero.Inventory.GetSlot(0).IsEmpty.Should().BeTrue("the charge was set down");
        h.Step(Burnt);
        return h;
    }

    private static MapProp Prop(ActionHarness h)
    {
        h.World.Chunks.Props.TryGetPropAt(3, 0, out MapProp prop).Should().BeTrue();
        return prop;
    }

    private static Chunk2D ChunkAt(ActionHarness h, int x, int y) =>
        h.World.Chunks.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y));
}
