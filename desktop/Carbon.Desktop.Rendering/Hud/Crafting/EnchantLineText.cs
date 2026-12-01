// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;

namespace Carbon.Desktop.Rendering.Hud.Crafting;

/// <summary>
/// Player-facing text of one enchant line (ADR-052), shared by the Enchanting panel and the item tooltip:
/// <c>Keen Edge III</c> and its effect <c>+6% damage</c>. Level-scaled effects (Hale Heart, Arcane Lining) show the
/// value the item actually grants.
/// </summary>
internal static class EnchantLineText
{
    /// <summary>Gets the line's name with its roman rank, e.g. <c>Keen Edge III</c>.</summary>
    /// <param name="def">Enchant.</param>
    /// <param name="rank">Rank.</param>
    /// <returns>The text.</returns>
    public static string Name(EnchantDefinition def, byte rank)
    {
        ArgumentNullException.ThrowIfNull(def);
        return string.Concat(GameText.Get(EnchantText.NameKey(def.Code)), " ", EnchantmentCatalog.RomanRank(rank));
    }

    /// <summary>Gets the line's effect on the item <paramref name="itemId"/>, e.g. <c>+6% damage</c>.</summary>
    /// <param name="rules">Item rules.</param>
    /// <param name="itemId">The enchanted item.</param>
    /// <param name="def">Enchant.</param>
    /// <param name="rank">Rank.</param>
    /// <returns>The text.</returns>
    public static string Effect(ItemRules rules, uint itemId, EnchantDefinition def, byte rank)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(def);
        float value = def.ValueAt(rank);
        if (def.Effect is EnchantEffect.HealthPerItemLevel or EnchantEffect.ManaPerItemLevel)
        {
            int requiredLevel = rules.Items.TryGet(itemId, out ItemArchetype? item) ? item.RequiredLevel : 1;
            value = MathF.Round(value * (requiredLevel + 4f));
        }

        string shown = MathF.Abs(value - MathF.Round(value)) < 0.05f
            ? ((int)MathF.Round(value)).ToString(CultureInfo.InvariantCulture)
            : value.ToString("0.#", CultureInfo.InvariantCulture);
        return GameText.Format(EnchantText.EffectKey(def.Effect), new TextArg("value", shown));
    }

    /// <summary>Gets the full tooltip line, e.g. <c>Keen Edge III (+6% damage)</c>.</summary>
    /// <param name="rules">Item rules.</param>
    /// <param name="itemId">The enchanted item.</param>
    /// <param name="line">The line.</param>
    /// <returns>The text, or <see langword="null"/> for an unknown enchant.</returns>
    public static string? Describe(ItemRules rules, uint itemId, EnchantLine line)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return rules.Enchantments.TryGet(line.EnchantId, out EnchantDefinition def)
            ? string.Concat(Name(def, line.Rank), " (", Effect(rules, itemId, def, line.Rank), ")")
            : null;
    }
}
