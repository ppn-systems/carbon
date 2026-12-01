// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Text;
using Carbon.Contracts.Common;
using Carbon.Items.Enchanting;

namespace Carbon.Desktop.Abstractions.Localization;

/// <summary>
/// Localization keys of the Enchanting system (ADR-052): <c>enchant.&lt;code&gt;.name</c> for an enchant, one
/// <c>enchanting.effect.&lt;effect&gt;</c> template (<c>{value}</c>) per <see cref="EnchantEffect"/> and one
/// <c>enchanting.error.&lt;error&gt;</c> message per <see cref="EnchantError"/>. Keys are built once.
/// </summary>
public static class EnchantText
{
    private static readonly string[] s_effectKeys = BuildEffectKeys();

    /// <summary>Gets the name key of the enchant <paramref name="code"/> (<c>enchant.keen_edge.name</c>).</summary>
    /// <param name="code">Enchant code.</param>
    /// <returns>The key.</returns>
    public static string NameKey(string code) => string.Concat("enchant.", code, ".name");

    /// <summary>Gets the effect template key of <paramref name="effect"/> (<c>enchanting.effect.weapon_damage_percent</c>).</summary>
    /// <param name="effect">Effect.</param>
    /// <returns>The key.</returns>
    public static string EffectKey(EnchantEffect effect) =>
        (uint)effect < (uint)s_effectKeys.Length ? s_effectKeys[(int)effect] : s_effectKeys[0];

    /// <summary>Gets the message key of a refusal.</summary>
    /// <param name="error">Refusal.</param>
    /// <returns>The key.</returns>
    public static string ErrorKey(EnchantError error) => error switch
    {
        EnchantError.ItemMismatch => "enchanting.error.item_mismatch",
        EnchantError.NotEnchantable => "enchanting.error.not_enchantable",
        EnchantError.ScrollTooWeak => "enchanting.error.scroll_too_weak",
        EnchantError.LineCapReached => "enchanting.error.line_cap",
        EnchantError.PoolExhausted => "enchanting.error.pool_exhausted",
        EnchantError.MissingScroll => "enchanting.error.missing_scroll",
        EnchantError.NotEnoughGold => "enchanting.error.not_enough_gold",
        EnchantError.OutOfRange => "enchanting.error.out_of_range",
        EnchantError.NoSuchLine => "enchanting.error.no_such_line",
        EnchantError.None or EnchantError.InvalidRequest => "enchanting.error.invalid",
        _ => "enchanting.error.invalid",
    };

    private static string[] BuildEffectKeys()
    {
        EnchantEffect[] effects = Enum.GetValues<EnchantEffect>();
        int max = 0;
        foreach (EnchantEffect effect in effects)
        {
            max = Math.Max(max, (int)effect);
        }

        string[] keys = new string[max + 1];
        foreach (EnchantEffect effect in effects)
        {
            keys[(int)effect] = "enchanting.effect." + ToSnake(effect.ToString());
        }

        return keys;
    }

    private static string ToSnake(string pascal)
    {
        StringBuilder sb = new(pascal.Length + 8);
        for (int i = 0; i < pascal.Length; i++)
        {
            char c = pascal[i];
            if (char.IsUpper(c) && i > 0)
            {
                _ = sb.Append('_');
            }

            _ = sb.Append(char.ToLowerInvariant(c));
        }

        return sb.ToString();
    }
}
