// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using FluentAssertions;
using Xunit;
using Carbon.Items.Catalog.Tools;

namespace Carbon.Items.Tests;

public sealed class PropHarvestCatalogTests
{
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();
    private static readonly PropHarvestTable s_harvest = PropHarvestTable.LoadEmbedded();

    // Props that are scenery, not resources.
    private static readonly HashSet<MapPropKind> s_notHarvestable =
    [
        MapPropKind.None, MapPropKind.AncientShrine, MapPropKind.SoulBrazier, MapPropKind.IcicleCluster, MapPropKind.FrozenBones,
        MapPropKind.BuriedPillar, MapPropKind.SandDrift, MapPropKind.CaveRoots, MapPropKind.GlowCaps, MapPropKind.EmberCrack,
        MapPropKind.BasaltShards,
        // The scenery of the land below the mines (ADR-227).
        MapPropKind.GiantGlowcap, MapPropKind.MossyBoulder, MapPropKind.SporePods, MapPropKind.DripstoneCluster,
        MapPropKind.DrownedPillar, MapPropKind.LightReeds, MapPropKind.WaveWornRock, MapPropKind.ShellHeap, MapPropKind.CrystalSpire,
        MapPropKind.CrystalFan, MapPropKind.SingingShards, MapPropKind.CinderChimney, MapPropKind.ObsidianBlades,
        MapPropKind.CooledFlow, MapPropKind.EmberGeode,
        // A motherlode pays shares of the veins it is made of (ADR-194 D8), not a harvest entry of its own.
        MapPropKind.Motherlode,
    ];

    // The exact item each prop drops. A tag check is not enough: a berry herb is a "plant" too, and that is how a
    // mushroom once dropped berry herbs. Change a drop here and in props.json together.
    private static readonly Dictionary<MapPropKind, string> s_expectedDrop = new()
    {
        [MapPropKind.OakTree] = "wood_log",
        [MapPropKind.PineTree] = "wood_log",
        [MapPropKind.SnowPine] = "wood_log",
        [MapPropKind.PalmTree] = "wood_log",
        [MapPropKind.BirchTree] = "wood_log",
        [MapPropKind.WillowTree] = "wood_log",
        [MapPropKind.DeadTree] = "wood_log",
        [MapPropKind.AcaciaTree] = "wood_log",
        [MapPropKind.CherryBlossomTree] = "wood_log",
        [MapPropKind.Boulder] = "stone_chunk",
        [MapPropKind.GreatRock] = "stone_chunk",
        [MapPropKind.CrackedWall] = "stone_chunk",
        [MapPropKind.BasaltPillar] = "stone_chunk",
        [MapPropKind.CopperVein] = "copper_ore",
        [MapPropKind.IronVein] = "iron_ore",
        [MapPropKind.SilverVein] = "silverthorn_ore",
        [MapPropKind.GoldVein] = "gold_ore",
        [MapPropKind.EmberiteVein] = "emberite_ore",
        [MapPropKind.StarfallVein] = "starfall_ore",
        [MapPropKind.CoalDeposit] = "coal",
        [MapPropKind.CrystalCluster] = "mana_crystal",
        [MapPropKind.GlacialCrystal] = "mana_crystal",
        [MapPropKind.Cactus] = "cactus_fiber",
        [MapPropKind.Bush] = "berries",
        [MapPropKind.MushroomCluster] = "wild_mushroom",
        [MapPropKind.DryBush] = "plant_fiber",
        [MapPropKind.DuneGrass] = "plant_fiber",
        [MapPropKind.LooseStones] = "stone_chunk",
        [MapPropKind.FallenBranch] = "wood_log",
        [MapPropKind.BonePile] = "bone_shard",
        [MapPropKind.CobwebCluster] = "silk_thread",
        [MapPropKind.StalagmiteSpire] = "stone_chunk",
        [MapPropKind.FloorSpikeTrap] = "iron_nails",
        [MapPropKind.ToxicSporeVent] = "wild_mushroom",
        [MapPropKind.FrostRimeTrap] = "stone_chunk",
        [MapPropKind.SandBladeTrap] = "iron_nails",
        [MapPropKind.EmberVent] = "coal",
        [MapPropKind.GlowcapBed] = "lumen_cap",
        [MapPropKind.PearlClam] = "black_pearl",
        [MapPropKind.GeodeBoulder] = "rough_gem",
        [MapPropKind.ResonantVein] = "resonant_shard",
        [MapPropKind.SlagheartVein] = "slagheart",
    };

    // The exact bonus item each prop may drop; props not listed have no bonus.
    private static readonly Dictionary<MapPropKind, string> s_expectedBonus = new()
    {
        [MapPropKind.GoldVein] = "rough_gem",
        [MapPropKind.BasaltPillar] = "rough_gem",
        [MapPropKind.MushroomCluster] = "glowcap",
        [MapPropKind.PalmTree] = "coconut",
        [MapPropKind.DeadTree] = "charcoal",
        [MapPropKind.BonePile] = "bone",
        [MapPropKind.StalagmiteSpire] = "rough_gem",
        [MapPropKind.ToxicSporeVent] = "glowcap",

        // ADR-103 D6: seeds found when cutting grass and shrubs.
        [MapPropKind.DuneGrass] = "wheat_seed",
        [MapPropKind.DryBush] = "carrot_seed",
        [MapPropKind.Bush] = "potato_seed",
    };

    [Fact]
    public void ResolveDrop_EveryPropType_DropsExactlyTheExpectedItem()
    {
        foreach (MapPropKind type in Enum.GetValues<MapPropKind>())
        {
            ItemSlot drop = PropHarvestDropResolver.ResolveDrop(s_rules, s_harvest, type, out uint xp);
            if (s_notHarvestable.Contains(type))
            {
                drop.IsEmpty.Should().BeTrue($"{type} has no harvest entry");
                xp.Should().Be(0U, $"{type} has no harvest entry");
                continue;
            }

            s_expectedDrop.Should().ContainKey(type, $"add the expected drop for {type} to this test");
            xp.Should().BePositive($"{type} grants harvest XP");
            s_harvest.TryGet(type, out PropHarvestRule rule).Should().BeTrue($"{type} needs a props.json harvest entry");
            rule.ItemCode.Should().Be(s_expectedDrop[type], $"{type} must drop {s_expectedDrop[type]}");
            s_rules.ItemCatalog.TryGetByCode(rule.ItemCode, out _).Should().BeTrue($"{type} drops an items.json item");
            if (MapProp.IsTree(type))
            {
                drop.IsEmpty.Should().BeTrue($"a felled {type} drops its wood through the growth stages");
                continue;
            }

            drop.ItemId.Should().Be(s_rules.ItemCatalog.ResolveId(s_expectedDrop[type]), $"{type} must drop {s_expectedDrop[type]}");
            drop.Quantity.Should().BePositive();
        }
    }

    [Fact]
    public void ResolveBonusDrop_EveryPropType_RollsOnlyTheExpectedBonus()
    {
        foreach (MapPropKind type in Enum.GetValues<MapPropKind>())
        {
            ItemSlot lucky = PropHarvestDropResolver.ResolveBonusDrop(s_rules, s_harvest, type, roll: 0f);
            ItemSlot unlucky = PropHarvestDropResolver.ResolveBonusDrop(s_rules, s_harvest, type, roll: 0.999f);
            unlucky.IsEmpty.Should().BeTrue($"{type}'s bonus is a low-chance roll");
            if (s_expectedBonus.TryGetValue(type, out string? bonus))
            {
                lucky.ItemId.Should().Be(s_rules.ItemCatalog.ResolveId(bonus), $"{type}'s bonus is {bonus}");
            }
            else
            {
                lucky.IsEmpty.Should().BeTrue($"{type} has no bonus drop");
            }
        }
    }

    [Fact]
    public void ResolveDrop_MushroomCluster_DropsAMushroomThatIsFood()
    {
        ItemSlot drop = PropHarvestDropResolver.ResolveDrop(s_rules, s_harvest, MapPropKind.MushroomCluster, out _);
        s_rules.ItemCatalog.TryGet(drop.ItemId, out ItemCatalogEntry? item).Should().BeTrue();

        item!.Code.Should().Contain("mushroom", "a mushroom prop drops a mushroom, not a herb or berries");
        item.Tags.Should().Contain("food");
    }
}
