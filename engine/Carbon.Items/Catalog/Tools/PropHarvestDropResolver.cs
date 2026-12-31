// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Data;
using Carbon.Maps.Props;

namespace Carbon.Items.Catalog.Tools;

/// <summary>
/// Resolves what a broken prop drops from the <c>props.json</c> harvest table (<see cref="PropHarvestTable"/>). Items are
/// resolved by code from the active <c>items.json</c> catalog (<see cref="ItemRules.ItemCatalog"/>), never from raw
/// numeric ids.
/// </summary>
public static class PropHarvestDropResolver
{
    /// <summary>
    /// Resolves the bonus drop of a broken prop: its harvest entry's bonus item when <paramref name="roll"/> (uniform in
    /// [0, 1)) is below the bonus chance.
    /// </summary>
    /// <param name="rules">Item tables the drop codes resolve against.</param>
    /// <param name="harvest">The harvest table from <c>props.json</c>.</param>
    /// <param name="propType">Broken prop type.</param>
    /// <param name="roll">A uniform roll in [0, 1) from the server's gameplay entropy.</param>
    /// <returns>The bonus stack, or <see cref="ItemSlot.Empty"/>.</returns>
    public static ItemSlot ResolveBonusDrop(ItemRules rules, PropHarvestTable harvest, MapPropKind propType, float roll)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(harvest);
        return harvest.TryGet(propType, out PropHarvestRule rule) && rule.BonusItemCode is not null && roll < rule.BonusChance
            && rules.ItemCatalog.TryGetByCode(rule.BonusItemCode, out ItemCatalogEntry? bonus)
            ? new ItemSlot(bonus.Id, rule.BonusQuantity)
            : ItemSlot.Empty;
    }

    /// <summary>
    /// Resolves the dropped item stack and XP reward for a broken prop. Trees return no stack (their wood comes from the
    /// growth stages) but still return their XP.
    /// </summary>
    /// <param name="rules">Item tables the drop codes resolve against.</param>
    /// <param name="harvest">The harvest table from <c>props.json</c>.</param>
    /// <param name="propType">Broken prop type.</param>
    /// <param name="xpReward">Harvest XP (<c>0</c> when the prop yields nothing).</param>
    /// <returns>The dropped stack, or <see cref="ItemSlot.Empty"/> for props that yield nothing.</returns>
    public static ItemSlot ResolveDrop(ItemRules rules, PropHarvestTable harvest, MapPropKind propType, out uint xpReward)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(harvest);
        if (!harvest.TryGet(propType, out PropHarvestRule rule) || !rules.ItemCatalog.TryGetByCode(rule.ItemCode, out ItemCatalogEntry? item))
        {
            xpReward = 0U;
            return ItemSlot.Empty;
        }

        xpReward = rule.Xp;
        return rule.Quantity > 0 ? new ItemSlot(item.Id, rule.Quantity) : ItemSlot.Empty;
    }
}
