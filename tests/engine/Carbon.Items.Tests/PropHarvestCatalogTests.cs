// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Props;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

public sealed class PropHarvestCatalogTests
{
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();
    private static readonly PropHarvestTable s_harvest = PropHarvestTable.LoadEmbedded();

    // Props that are scenery, not resources.
    private static readonly HashSet<MapPropType> s_notHarvestable = [MapPropType.None, MapPropType.AncientShrine];

    // The exact item each prop drops. A tag check is not enough: a berry herb is a "plant" too, and that is how a
    // mushroom once dropped berry herbs. Change a drop here and in props.json together.
    private static readonly Dictionary<MapPropType, string> s_expectedDrop = new()
    {
        [MapPropType.OakTree] = "wood_log",
        [MapPropType.PineTree] = "wood_log",
        [MapPropType.SnowPine] = "wood_log",
        [MapPropType.PalmTree] = "wood_log",
        [MapPropType.BirchTree] = "wood_log",
        [MapPropType.WillowTree] = "wood_log",
        [MapPropType.DeadTree] = "wood_log",
        [MapPropType.AcaciaTree] = "wood_log",
        [MapPropType.CherryBlossomTree] = "wood_log",
        [MapPropType.Boulder] = "stone_chunk",
        [MapPropType.BasaltPillar] = "stone_chunk",
        [MapPropType.CopperVein] = "copper_ore",
        [MapPropType.IronVein] = "iron_ore",
        [MapPropType.SilverVein] = "silverthorn_ore",
        [MapPropType.GoldVein] = "gold_ore",
        [MapPropType.EmberiteVein] = "emberite_ore",
        [MapPropType.StarfallVein] = "starfall_ore",
        [MapPropType.CoalDeposit] = "coal",
        [MapPropType.CrystalCluster] = "mana_crystal",
        [MapPropType.GlacialCrystal] = "mana_crystal",
        [MapPropType.Cactus] = "cactus_fiber",
        [MapPropType.Bush] = "berries",
        [MapPropType.MushroomCluster] = "wild_mushroom",
        [MapPropType.DryBush] = "plant_fiber",
        [MapPropType.DuneGrass] = "plant_fiber",
        [MapPropType.LooseStones] = "stone_chunk",
        [MapPropType.FallenBranch] = "wood_log",
    };

    // The exact bonus item each prop may drop; props not listed have no bonus.
    private static readonly Dictionary<MapPropType, string> s_expectedBonus = new()
    {
        [MapPropType.GoldVein] = "rough_gem",
        [MapPropType.BasaltPillar] = "rough_gem",
        [MapPropType.MushroomCluster] = "glowcap",
        [MapPropType.PalmTree] = "coconut",
        [MapPropType.DeadTree] = "charcoal",
    };

    [Fact]
    public void ResolveDrop_EveryPropType_DropsExactlyTheExpectedItem()
    {
        foreach (MapPropType type in Enum.GetValues<MapPropType>())
        {
            ItemSlot drop = PropHarvestCatalog.ResolveDrop(s_rules, s_harvest, type, out uint xp);
            if (s_notHarvestable.Contains(type))
            {
                drop.IsEmpty.Should().BeTrue($"{type} is scenery");
                xp.Should().Be(0U, $"{type} is scenery");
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
        foreach (MapPropType type in Enum.GetValues<MapPropType>())
        {
            ItemSlot lucky = PropHarvestCatalog.ResolveBonusDrop(s_rules, s_harvest, type, roll: 0f);
            ItemSlot unlucky = PropHarvestCatalog.ResolveBonusDrop(s_rules, s_harvest, type, roll: 0.999f);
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
        ItemSlot drop = PropHarvestCatalog.ResolveDrop(s_rules, s_harvest, MapPropType.MushroomCluster, out _);
        s_rules.ItemCatalog.TryGet(drop.ItemId, out ItemCatalogEntry? item).Should().BeTrue();

        item!.Code.Should().Contain("mushroom", "a mushroom prop drops a mushroom, not a herb or berries");
        item.Tags.Should().Contain("food");
    }
}
