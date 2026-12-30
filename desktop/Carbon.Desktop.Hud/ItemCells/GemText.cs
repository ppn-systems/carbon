// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Sockets;

namespace Carbon.Desktop.Hud.ItemCells;

/// <summary>Localized names and effects of gems (ADR-093), for the forge socket tab, tooltips and notices.</summary>
internal static class GemText
{
    /// <summary>Gets the localized name of <paramref name="gem"/> (empty for no gem).</summary>
    /// <param name="rules">Item rules, which say what item a gem is.</param>
    /// <param name="gem">Gem.</param>
    /// <returns>The name.</returns>
    internal static string Name(ItemRules rules, Gem gem) =>
        rules.ItemCatalog.TryGet(rules.Gems.ItemOf(gem), out ItemCatalogEntry? item) ? GameText.ItemName(item.Code, item.Name) : string.Empty;

    /// <summary>Gets the names of gem items sent as their codes (the cut notice).</summary>
    /// <param name="codes">Item codes.</param>
    /// <returns>The names, separated by commas.</returns>
    internal static string Names(IReadOnlyList<string> codes)
    {
        StringBuilder names = new();
        for (int i = 0; i < codes.Count; i++)
        {
            _ = names.Append(i == 0 ? string.Empty : ", ").Append(GameText.ItemName(codes[i], codes[i]));
        }

        return names.ToString();
    }

    /// <summary>Gets what <paramref name="gem"/> gives in a weapon or in armor, e.g. "+2% damage".</summary>
    /// <param name="rules">Item rules.</param>
    /// <param name="gem">Gem.</param>
    /// <param name="inWeapon">Whether it sits in a weapon.</param>
    /// <returns>The effect line.</returns>
    internal static string Effect(ItemRules rules, Gem gem, bool inWeapon)
    {
        (GemStat stat, float value) = rules.Gems.GetEffect(gem, inWeapon);
        string key = stat switch
        {
            GemStat.DamagePercent => "gem.stat.damage",
            GemStat.MaxHealthPercent => "gem.stat.max_health",
            GemStat.MaxManaPercent => "gem.stat.max_mana",
            GemStat.AttackSpeedPercent => "gem.stat.attack_speed",
            GemStat.StaminaRegenPercent => "gem.stat.stamina_regen",
            GemStat.CritChancePercent => "gem.stat.crit_chance",
            GemStat.ArmorPercent => "gem.stat.armor",
            GemStat.ExecuteDamagePercent => "gem.stat.execute",
            GemStat.ThornsPercent => "gem.stat.thorns",
            GemStat.PowerGainPercent => "gem.stat.power_gain",
            GemStat.PotentialGainPercent => "gem.stat.potential_gain",
            GemStat.GoldGainPercent => "gem.stat.gold_gain",
            GemStat.CritDamagePercent => "gem.stat.crit_damage",
            GemStat.BurnWardPercent => "gem.stat.burn_ward",
            GemStat.StaminaCostPercent => "gem.stat.stamina_cost",
            GemStat.MoveSpeedPercent => "gem.stat.move_speed",
            GemStat.HealthRegenPercent => "gem.stat.health_regen",
            GemStat.PoisonWardPercent => "gem.stat.poison_ward",
            GemStat.DurabilityLossPercent => "gem.stat.wear",
            GemStat.FrostWardPercent => "gem.stat.frost_ward",
            GemStat.None or _ => "tooltip.category.item",
        };
        return GameText.Format(key, new TextArg("value", value, decimals: 1));
    }
}
