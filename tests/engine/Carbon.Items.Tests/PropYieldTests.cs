// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Items.Catalog;
using Carbon.Items.Catalog.Tools;
using Carbon.Items.Containers;
using Carbon.Items.Harvesting;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Primitives.Random;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

public sealed class PropYieldTests
{
    private const ulong Tick = 4321UL;
    private const int TileX = -3;
    private const int TileY = 7;
    private const ulong NetworkId = 99UL;

    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();
    private static readonly PropHarvestTable s_harvest = PropHarvestTable.LoadEmbedded();
    private static readonly GameplayKey s_key = GameplayKey.FromBytes([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16]);

    // A mature tree always drops its sapling, so the draws are told apart by what comes, not by luck.
    private static readonly TreeGrowthRules s_trees = Trees(matureSaplingChance: 1f, stumpSaplingChance: 0f);

    private static ulong Tile => ((ulong)unchecked((uint)TileX) << 32) | TileY;

    [Fact]
    public void Resolve_MatureTree_DropsWoodThenSaplingThenYieldLinesThenBonus()
    {
        // A tick and a key on which the palm's coconut roll, drawn after the sapling, comes up.
        ulong tick = TickWherePalmDropsACoconut();

        (List<HarvestDrop> drops, _) = Resolve(MapPropKind.PalmTree, TreeGrowthStage.Mature, new Harvester(NetworkId, 1f, 1f, 1f), tick);

        drops.Should().Equal(
            Stack("wood_log", s_trees.MatureYield, Vector2.Zero),
            Stack(PropYield.SaplingCode, 1, new Vector2(6f, 4f)),
            Stack("wood_log", 1, new Vector2(-6f, 4f)),
            Stack(PropYield.ArcaneDustCode, 1, new Vector2(0f, -6f)),
            Stack("coconut", drops[^1].Item.Quantity, new Vector2(-6f, 4f)));
        drops.Count.Should().Be(PropYield.MaxDrops);
    }

    [Theory]
    [InlineData(TreeGrowthStage.Stump)]
    [InlineData(TreeGrowthStage.Young)]
    public void Resolve_TreeStillGrowing_GivesTheWoodOfItsStageAndLittleExperience(TreeGrowthStage stage)
    {
        (List<HarvestDrop> drops, uint experience) = Resolve(MapPropKind.OakTree, stage, new Harvester(NetworkId, 0f, 0f, 1f));

        drops.Should().Equal(Stack("wood_log", s_trees.YieldOf(stage), Vector2.Zero));
        experience.Should().Be(3U);
    }

    [Fact]
    public void Resolve_Sapling_GivesTheSaplingAndNothingElse()
    {
        BrokenProp sapling = new(MapPropKind.OakTree, TreeGrowthStage.Sapling, TileX, TileY);

        (List<HarvestDrop> drops, uint experience) = Resolve(sapling.Type, sapling.Stage, new Harvester(NetworkId, 1f, 1f, 2f));

        PropYield.IsHarvest(in sapling).Should().BeFalse();
        drops.Should().Equal(Stack(PropYield.SaplingCode, 1, new Vector2(6f, 4f)));
        experience.Should().Be(0U);
    }

    [Fact]
    public void Resolve_Vein_DropsTheOreThenYieldLinesThenItsVeinBonus()
    {
        ulong tick = Tick;
        while (s_key.CreateRandom(GameplayDomain.VeinBonus, tick, Tile).NextFloat() >= 0.01f)
        {
            tick++;
        }

        (List<HarvestDrop> drops, uint experience) = Resolve(MapPropKind.GoldVein, TreeGrowthStage.Mature, new Harvester(NetworkId, 1f, 0f, 1f), tick);

        ItemSlot ore = PropHarvestDropResolver.ResolveDrop(s_rules, s_harvest, MapPropKind.GoldVein, out uint table);
        drops.Should().HaveCount(3);
        drops[0].Should().Be(new HarvestDrop(ore, Vector2.Zero));
        drops[1].Should().Be(new HarvestDrop(new ItemSlot(ore.ItemId, 1), new Vector2(-6f, 4f)));
        drops[2].Item.ItemId.Should().Be(s_rules.ItemCatalog.ResolveId("rough_gem"));
        drops[2].Offset.Should().Be(new Vector2(6f, 4f));
        experience.Should().Be(table);
    }

    [Fact]
    public void Resolve_Blessed_GivesTheShareMoreByTheRollOfTheHarvester()
    {
        (List<HarvestDrop> plain, _) = Resolve(MapPropKind.OakTree, TreeGrowthStage.Mature, new Harvester(NetworkId, 0f, 0f, 1f));
        (List<HarvestDrop> blessed, _) = Resolve(MapPropKind.OakTree, TreeGrowthStage.Mature, new Harvester(NetworkId, 0f, 0f, 1.5f));

        float extra = s_trees.MatureYield * 0.5f;
        float roll = s_key.CreateRandom(GameplayDomain.ShrineYield, Tick, NetworkId, Tile).NextFloat();
        int more = (int)extra + (roll < extra - (int)extra ? 1 : 0);
        blessed[0].Item.Quantity.Should().Be(plain[0].Item.Quantity + more);
        blessed[1].Should().Be(plain[1], "a blessing does not add saplings");
    }

    [Fact]
    public void Resolve_SameKeyTickAndTile_GivesTheSameStacks()
    {
        Harvester harvester = new(NetworkId, 0.5f, 0.5f, 1.25f);

        (List<HarvestDrop> first, _) = Resolve(MapPropKind.PalmTree, TreeGrowthStage.Mature, harvester);
        (List<HarvestDrop> again, _) = Resolve(MapPropKind.PalmTree, TreeGrowthStage.Mature, harvester);

        again.Should().Equal(first);
    }

    [Theory]
    [InlineData(PropCategory.Mineral, ToolTargetKind.Mineral)]
    [InlineData(PropCategory.Flora, ToolTargetKind.Flora)]
    [InlineData(PropCategory.None, ToolTargetKind.Flora)]
    public void TargetOf_Category_JudgesMineralsAsStoneAndTheRestAsPlants(PropCategory category, ToolTargetKind target) =>
        PropToolRule.TargetOf(category).Should().Be(target);

    private static ulong TickWherePalmDropsACoconut()
    {
        for (ulong tick = Tick; ; tick++)
        {
            DeterministicRandom random = s_key.CreateRandom(GameplayDomain.SaplingDrop, tick, Tile);
            _ = random.NextBool(s_trees.MatureSaplingChance);
            if (!PropHarvestDropResolver.ResolveBonusDrop(s_rules, s_harvest, MapPropKind.PalmTree, random.NextFloat()).IsEmpty)
            {
                return tick;
            }
        }
    }

    private static (List<HarvestDrop> Drops, uint Experience) Resolve(
        MapPropKind type, TreeGrowthStage stage, Harvester harvester, ulong tick = Tick)
    {
        Span<HarvestDrop> drops = stackalloc HarvestDrop[PropYield.MaxDrops];
        BrokenProp prop = new(type, stage, TileX, TileY);
        HarvestYield yield = PropYield.Resolve(s_rules, s_harvest, s_trees, in prop, in harvester, s_key, tick, drops);
        return ([.. drops[..yield.DropCount]], yield.Experience);
    }

    private static HarvestDrop Stack(string code, int quantity, Vector2 offset) =>
        new(new ItemSlot(s_rules.ItemCatalog.ResolveId(code), quantity), offset);

    private static TreeGrowthRules Trees(float matureSaplingChance, float stumpSaplingChance)
    {
        TreeGrowthRules shipped = PropRegrowthRules.LoadEmbedded().Trees;
        return new TreeGrowthRules(
            shipped.Stump,
            shipped.Sapling,
            shipped.Young,
            shipped.MatureYield,
            matureSaplingChance,
            stumpSaplingChance,
            shipped.DeferWithinTiles,
            shipped.DigBareHandDamage,
            shipped.DigAxeEfficiency);
    }
}
