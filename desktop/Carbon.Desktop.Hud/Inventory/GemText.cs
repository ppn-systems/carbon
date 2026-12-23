// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Items.Catalog;
using Carbon.Items.Sockets;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>Localized names and effects of gems (ADR-093), for the forge socket tab, tooltips and notices.</summary>
internal static class GemText
{
    private static readonly string[] s_codes =
    [
        "ruby_1", "ruby_2", "ruby_3", "sapphire_1", "sapphire_2", "sapphire_3", "emerald_1", "emerald_2", "emerald_3",
        "topaz_1", "topaz_2", "topaz_3", "amethyst_1", "amethyst_2", "amethyst_3",
    ];

    /// <summary>Gets the localized name of <paramref name="gem"/> (empty for no gem).</summary>
    /// <param name="gem">Gem.</param>
    /// <returns>The name.</returns>
    internal static string Name(Gem gem) => gem.IsValid ? GameText.ItemName(s_codes[gem.Code - 1], s_codes[gem.Code - 1]) : string.Empty;

    /// <summary>Gets the gem name of an item id sent as text (chat notices).</summary>
    /// <param name="itemId">Item id as invariant text.</param>
    /// <returns>The name, or the text itself when it is no gem.</returns>
    internal static string Name(string itemId) =>
        uint.TryParse(itemId, NumberStyles.None, CultureInfo.InvariantCulture, out uint id) && Gem.FromItem(id).IsValid ? Name(Gem.FromItem(id)) : itemId;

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
            GemStat.None or _ => "tooltip.category.item",
        };
        return GameText.Format(key, new TextArg("value", value.ToString("0.#", CultureInfo.InvariantCulture)));
    }
}
