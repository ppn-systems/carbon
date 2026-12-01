// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Props;

namespace Carbon.Items.Catalog;

/// <summary>
/// Maps each harvestable <see cref="MapPropType"/> to its themed drop: trees → wood, boulders → stone, veins → their ore (silver veins → silverthorn, gold veins → gold ore, ADR-053),
/// crystals → mana crystal, cactus → cactus fiber, bushes → berries, dry bush and dune grass → plant fiber,
/// loose stones → stone, fallen branches → wood. Items are resolved by code from the active
/// <c>items.json</c> catalog (<see cref="ItemRules.ItemCatalog"/>), never from raw numeric ids.
/// </summary>
public static class PropHarvestCatalog
{
    /// <summary>Gets the chance in [0, 1] that a mined gold vein also drops one rough gem (ADR-053).</summary>
    public const float GoldVeinGemChance = 0.15f;

    /// <summary>
    /// Resolves the low-chance bonus drop of a destroyed prop: a gold vein also yields one rough gem when
    /// <paramref name="roll"/> (uniform in [0, 1)) is below <see cref="GoldVeinGemChance"/>.
    /// </summary>
    /// <param name="rules">Item tables the drop codes resolve against.</param>
    /// <param name="propType">Destroyed prop type.</param>
    /// <param name="roll">A uniform roll in [0, 1) from the server's gameplay entropy.</param>
    /// <returns>The bonus stack, or <see cref="ItemSlot.Empty"/>.</returns>
    public static ItemSlot ResolveBonusDrop(ItemRules rules, MapPropType propType, float roll)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return propType == MapPropType.GoldVein && roll < GoldVeinGemChance && rules.ItemCatalog.TryGetByCode("rough_gem", out ItemCatalogEntry? gem)
            ? new ItemSlot(gem.Id, 1)
            : ItemSlot.Empty;
    }

    /// <summary>Resolves the dropped item stack and XP reward for a destroyed prop.</summary>
    /// <param name="rules">Item tables the drop codes resolve against.</param>
    /// <param name="propType">Destroyed prop type.</param>
    /// <param name="xpReward">Harvest XP (<c>0</c> when the prop yields nothing).</param>
    /// <returns>The dropped stack, or <see cref="ItemSlot.Empty"/> for props that yield nothing.</returns>
    public static ItemSlot ResolveDrop(ItemRules rules, MapPropType propType, out uint xpReward)
    {
        ArgumentNullException.ThrowIfNull(rules);
        (string? code, int quantity, uint xp) = propType switch
        {
            MapPropType.OakTree or MapPropType.PineTree or MapPropType.SnowPine or MapPropType.PalmTree
                or MapPropType.BirchTree or MapPropType.WillowTree or MapPropType.DeadTree
                or MapPropType.AcaciaTree or MapPropType.CherryBlossomTree => ("wood_log", 3, 15U),
            MapPropType.Boulder or MapPropType.BasaltPillar => ("stone_chunk", 3, 15U),
            MapPropType.CoalDeposit => ("coal", 3, 15U),
            MapPropType.CopperVein => ("copper_ore", 2, 20U),
            MapPropType.IronVein => ("iron_ore", 2, 20U),
            MapPropType.SilverVein => ("silverthorn_ore", 2, 34U),
            MapPropType.GoldVein => ("gold_ore", 2, 30U),
            MapPropType.EmberiteVein => ("emberite_ore", 2, 48U),
            MapPropType.StarfallVein => ("starfall_ore", 2, 70U),
            MapPropType.CrystalCluster or MapPropType.GlacialCrystal => ("mana_crystal", 2, 28U),
            MapPropType.Cactus => ("cactus_fiber", 2, 10U),
            MapPropType.Bush => ("berries", 2, 10U),
            MapPropType.MushroomCluster => ("berry_herb", 2, 10U),
            MapPropType.DryBush => ("plant_fiber", 2, 6U),
            MapPropType.DuneGrass => ("plant_fiber", 1, 4U),
            MapPropType.LooseStones => ("stone_chunk", 1, 3U),
            MapPropType.FallenBranch => ("wood_log", 1, 3U),
            MapPropType.None or MapPropType.AncientShrine => (null, 0, 0U),
            _ => (null, 0, 0U),
        };

        if (code is null || !rules.ItemCatalog.TryGetByCode(code, out ItemCatalogEntry? item))
        {
            xpReward = 0U;
            return ItemSlot.Empty;
        }

        xpReward = xp;
        return new ItemSlot(item.Id, quantity);
    }
}
