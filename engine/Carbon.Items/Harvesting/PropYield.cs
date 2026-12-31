// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Items.Catalog;
using Carbon.Items.Catalog.Tools;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Primitives.Random;

namespace Carbon.Items.Harvesting;

/// <summary>
/// What a broken prop gives (ADR-040 D1, ADR-052, ADR-126): a tree by the stage it stood at, every other prop by the
/// <c>harvest</c> table. Every roll is keyed by the tick and the tile on the secret key of that tick (ADR-026); those of
/// the harvester's yield lines and blessing by the harvester too.
/// </summary>
public static class PropYield
{
    /// <summary>Item code of the sapling a felled tree or a dug-up stump may drop.</summary>
    public const string SaplingCode = "sapling";

    /// <summary>Item code of the rare find a Gatherer's Luck line rolls.</summary>
    public const string ArcaneDustCode = "arcane_dust";

    /// <summary>The most stacks one prop gives.</summary>
    public const int MaxDrops = 5;

    private const uint DefaultExperience = 15U;
    private const uint GrowingTreeExperience = 3U;

    /// <summary>
    /// Gets whether breaking <paramref name="prop"/> is a harvest, which pays experience and is counted. Cutting a sapling
    /// before it has grown is not one: it only gives the sapling back.
    /// </summary>
    public static bool IsHarvest(in BrokenProp prop) => !(MapProp.IsTree(prop.Type) && prop.Stage == TreeGrowthStage.Sapling);

    /// <summary>
    /// Writes to <paramref name="drops"/>, in the order they are dropped, the stacks <paramref name="prop"/> leaves.
    /// </summary>
    /// <param name="rules">Item tables the drop codes resolve against.</param>
    /// <param name="tables">The harvest table and the growth stages of trees.</param>
    /// <param name="prop">The prop that broke.</param>
    /// <param name="harvester">Who broke it.</param>
    /// <param name="key">The secret key of <paramref name="tick"/>.</param>
    /// <param name="tick">The tick of the strike.</param>
    /// <param name="drops">At least <see cref="MaxDrops"/> entries.</param>
    public static HarvestYield Resolve(
        ItemRules rules,
        in HarvestTables tables,
        in BrokenProp prop,
        in Harvester harvester,
        GameplayKey key,
        ulong tick,
        Span<HarvestDrop> drops)
    {
        ArgumentNullException.ThrowIfNull(rules);
        (PropHarvestTable harvest, TreeGrowthRules trees) = tables;
        ArgumentNullException.ThrowIfNull(harvest, nameof(tables));
        ArgumentNullException.ThrowIfNull(trees, nameof(tables));
        Roll roll = new(key, tick, (ulong)TileKey.Pack(prop.TileX, prop.TileY));
        return MapProp.IsTree(prop.Type)
            ? FromTree(rules, harvest, trees, in prop, in harvester, in roll, drops)
            : FromProp(rules, harvest, in prop, in harvester, in roll, drops);
    }

    private static HarvestYield FromProp(
        ItemRules rules, PropHarvestTable harvest, in BrokenProp prop, in Harvester harvester, in Roll roll, Span<HarvestDrop> drops)
    {
        int count = 0;
        ItemSlot drop = PropHarvestDropResolver.ResolveDrop(rules, harvest, prop.Type, out uint experience);
        if (!drop.IsEmpty)
        {
            drop = drop with { Quantity = Blessed(drop.Quantity, in harvester, in roll) };
            drops[count++] = new HarvestDrop(drop, Vector2.Zero);
            AddEnchantYield(rules, drop.ItemId, in harvester, in roll, drops, ref count);
            DeterministicRandom random = roll.Key.CreateRandom(GameplayDomain.VeinBonus, roll.Tick, roll.Tile);
            ItemSlot bonus = PropHarvestDropResolver.ResolveBonusDrop(rules, harvest, prop.Type, random.NextFloat());
            if (!bonus.IsEmpty)
            {
                drops[count++] = new HarvestDrop(bonus, new Vector2(6f, 4f));
            }
        }

        return new HarvestYield(count, experience > 0U ? experience : DefaultExperience);
    }

    // Wood of the stage, the sapling, the yield lines, and a felled mature tree's bonus (a palm's coconuts), which is
    // drawn from the sapling's generator after the sapling.
    private static HarvestYield FromTree(
        ItemRules rules,
        PropHarvestTable harvest,
        TreeGrowthRules trees,
        in BrokenProp prop,
        in Harvester harvester,
        in Roll roll,
        Span<HarvestDrop> drops)
    {
        int count = 0;
        if (!IsHarvest(in prop))
        {
            // Uprooted: the sapling comes back, so a misplaced one can be moved.
            Add(rules, SaplingCode, 1, new Vector2(6f, 4f), drops, ref count);
            return new HarvestYield(count, 0U);
        }

        DeterministicRandom random = roll.Key.CreateRandom(GameplayDomain.SaplingDrop, roll.Tick, roll.Tile);
        int saplings = prop.Stage switch
        {
            TreeGrowthStage.Mature => random.NextBool(trees.SaplingChances.Mature) ? 1 : 0,
            TreeGrowthStage.Stump => random.NextBool(trees.SaplingChances.Stump) ? 1 : 0,
            TreeGrowthStage.Young or TreeGrowthStage.Sapling => 0, // a sapling returned above
            _ => 0,
        };
        _ = harvest.TryGet(prop.Type, out PropHarvestRule rule);
        int wood = trees.YieldOf(prop.Stage);
        Add(rules, rule.ItemCode, Blessed(wood, in harvester, in roll), Vector2.Zero, drops, ref count);
        Add(rules, SaplingCode, saplings, new Vector2(6f, 4f), drops, ref count);
        if (wood > 0 && rule.ItemCode is not null && rules.ItemCatalog.TryGetByCode(rule.ItemCode, out ItemCatalogEntry? item))
        {
            AddEnchantYield(rules, item.Id, in harvester, in roll, drops, ref count);
        }

        if (prop.Stage == TreeGrowthStage.Mature)
        {
            ItemSlot bonus = PropHarvestDropResolver.ResolveBonusDrop(rules, harvest, prop.Type, random.NextFloat());
            if (!bonus.IsEmpty)
            {
                drops[count++] = new HarvestDrop(bonus, new Vector2(-6f, 4f));
            }
        }

        _ = PropHarvestDropResolver.ResolveDrop(rules, harvest, prop.Type, out uint experience);
        return new HarvestYield(
            count, prop.Stage == TreeGrowthStage.Mature ? (experience > 0U ? experience : DefaultExperience) : GrowingTreeExperience);
    }

    // Rich Yield gives one more of what the prop gave, Gatherer's Luck one Arcane Dust.
    private static void AddEnchantYield(
        ItemRules rules, uint bonusItemId, in Harvester harvester, in Roll roll, Span<HarvestDrop> drops, ref int count)
    {
        if (harvester.BonusYieldChance <= 0f && harvester.RareFindChance <= 0f)
        {
            return;
        }

        DeterministicRandom random = roll.Key.CreateRandom(GameplayDomain.EnchantYield, roll.Tick, harvester.NetworkId, roll.Tile);
        if (bonusItemId != 0U && random.NextFloat() < harvester.BonusYieldChance)
        {
            drops[count++] = new HarvestDrop(new ItemSlot(bonusItemId, 1), new Vector2(-6f, 4f));
        }

        if (random.NextFloat() < harvester.RareFindChance)
        {
            Add(rules, ArcaneDustCode, 1, new Vector2(0f, -6f), drops, ref count);
        }
    }

    // A blessed harvest is worth more by a share: the whole part always, the rest by a secret roll.
    private static int Blessed(int quantity, in Harvester harvester, in Roll roll)
    {
        float multiplier = harvester.YieldMultiplier;
        if (multiplier <= 1f || quantity <= 0)
        {
            return quantity;
        }

        float extra = quantity * (multiplier - 1f);
        int whole = (int)extra;
        DeterministicRandom random = roll.Key.CreateRandom(GameplayDomain.ShrineYield, roll.Tick, harvester.NetworkId, roll.Tile);
        return quantity + whole + (random.NextFloat() < extra - whole ? 1 : 0);
    }

    private static void Add(ItemRules rules, string? code, int quantity, Vector2 offset, Span<HarvestDrop> drops, ref int count)
    {
        if (quantity > 0 && code is not null && rules.ItemCatalog.TryGetByCode(code, out ItemCatalogEntry? item))
        {
            drops[count++] = new HarvestDrop(new ItemSlot(item.Id, quantity), offset);
        }
    }

    private readonly record struct Roll(GameplayKey Key, ulong Tick, ulong Tile);
}
