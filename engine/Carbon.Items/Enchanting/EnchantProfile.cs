// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using Carbon.Contracts.Items.Inventory;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Sets;
using Carbon.Items.Sockets;

namespace Carbon.Items.Enchanting;

/// <summary>
/// The summed enchant values of everything a player wields and wears (ADR-052), one value per
/// <see cref="EnchantEffect"/>: the held weapon or tool and the armor and accessory slots, each only when the player
/// meets its required level (an under-levelled item gives no enchant bonus, like its base stats), plus the armor set
/// bonuses (ADR-087) that use an enchant hook (stamina regeneration and thorns) and the gems (ADR-093) that do (also
/// execute damage). Unmanaged and
/// recomputed with the derived stats, so the combat, stamina, status and harvest hooks read it without allocating.
/// </summary>
public struct EnchantProfile
{
    /// <summary>The number of effect slots (one past the largest <see cref="EnchantEffect"/> value).</summary>
    public const int Capacity = 32;

    /// <summary>The most stamina regeneration enchants and set bonuses add together, as a fraction.</summary>
    public const float MaxStaminaRegenBonus = 0.3f;

    private EffectValues _values;

    /// <summary>Gets the stamina regeneration multiplier of this profile, capped at <see cref="MaxStaminaRegenBonus"/>.</summary>
    public readonly float StaminaRegenScale => 1f + MathF.Min(MaxStaminaRegenBonus, this.Fraction(EnchantEffect.StaminaRegenPercent));

    /// <summary>Gets a value indicating whether no effect has a value.</summary>
    internal readonly bool IsEmpty
    {
        get
        {
            ReadOnlySpan<float> values = _values;
            for (int i = 0; i < values.Length; i++)
            {
                if (values[i] != 0f)
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>Gets the summed value of <paramref name="effect"/> in its <c>enchantments.json</c> unit.</summary>
    /// <param name="effect">Effect.</param>
    public readonly float this[EnchantEffect effect] => (uint)effect < Capacity ? _values[(int)effect] : 0f;

    /// <summary>Gets <paramref name="effect"/> as a fraction (value / 100) for percent effects.</summary>
    /// <param name="effect">Effect.</param>
    /// <returns>The fraction.</returns>
    public readonly float Fraction(EnchantEffect effect) => this[effect] * 0.01f;

    /// <summary>Adds <paramref name="value"/> to <paramref name="effect"/>.</summary>
    /// <param name="effect">Effect.</param>
    /// <param name="value">Value.</param>
    public void Add(EnchantEffect effect, float value)
    {
        if ((uint)effect < Capacity)
        {
            _values[(int)effect] += value;
        }
    }

    /// <summary>
    /// Sums the lines of the held item (hotbar <paramref name="selectedHotbarSlot"/>, weapons and tools only) and of the
    /// equipped armor and accessories (slots <c>36..41</c>), whatever their level (ADR-080).
    /// </summary>
    /// <param name="rules">Item rules.</param>
    /// <param name="inventory">Inventory with equipment slots.</param>
    /// <param name="selectedHotbarSlot">Held hotbar slot (<see cref="byte.MaxValue"/> = none).</param>
    /// <returns>The profile.</returns>
    public static EnchantProfile Sum(ItemRules rules, InventoryContainer inventory, byte selectedHotbarSlot)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(inventory);
        EnchantProfile profile = default;
        EnchantmentCatalog catalog = rules.Enchantments;
        for (int slotIdx = PlayerInventoryLayout.HeadSlot; slotIdx <= PlayerInventoryLayout.Accessory2Slot && slotIdx < inventory.Capacity; slotIdx++)
        {
            profile.AddItem(catalog, inventory.GetSlot(slotIdx));
        }

        if (selectedHotbarSlot < PlayerInventoryLayout.HotbarCount && selectedHotbarSlot < inventory.Capacity)
        {
            ItemSlot held = inventory.GetSlot(selectedHotbarSlot);
            if (!held.IsEmpty &&
                rules.Items.TryGet(held.ItemId, out ItemArchetype? def) &&
                def.Category is ItemCategory.Weapon or ItemCategory.Tool)
            {
                profile.AddItem(catalog, held);
            }
        }

        // ADR-087 D3: the set bonuses with an enchant hook add to the same total, so its caps apply to the sum.
        ItemSetBonus sets = rules.ItemSets.Sum(inventory);
        profile.Add(EnchantEffect.StaminaRegenPercent, sets.StaminaRegenPercent);
        profile.Add(EnchantEffect.ThornsPercent, sets.ThornsPercent);

        // ADR-093 D5: the gems with an enchant hook add to the same totals too.
        GemBonus gems = rules.Gems.Sum(rules, inventory, selectedHotbarSlot);
        profile.Add(EnchantEffect.StaminaRegenPercent, gems[GemStat.StaminaRegenPercent]);
        profile.Add(EnchantEffect.ThornsPercent, gems[GemStat.ThornsPercent]);
        profile.Add(EnchantEffect.ExecuteDamagePercent, gems[GemStat.ExecuteDamagePercent]);
        profile.Add(EnchantEffect.BleedChancePercent, gems[GemStat.BleedChancePercent]);
        profile.Add(EnchantEffect.StaminaCostPercent, gems[GemStat.StaminaCostPercent]);
        profile.Add(EnchantEffect.PoisonWardPercent, gems[GemStat.PoisonWardPercent]);
        profile.Add(EnchantEffect.BurnWardPercent, gems[GemStat.BurnWardPercent]);
        profile.Add(EnchantEffect.FrostWardPercent, gems[GemStat.FrostWardPercent]);
        return profile;
    }

    private void AddItem(EnchantmentCatalog catalog, in ItemSlot slot)
    {
        if (slot.IsEmpty || slot.Enchantments.PackedLines == 0UL)
        {
            return;
        }

        ItemEnchantments lines = slot.Enchantments;
        int count = lines.Count;
        for (int i = 0; i < count; i++)
        {
            EnchantLine line = lines[i];
            if (catalog.TryGet(line.EnchantId, out EnchantDefinition enchant))
            {
                this.Add(enchant.Effect, enchant.ValueAt(line.Rank));
            }
        }
    }

    [InlineArray(Capacity)]
    private struct EffectValues
    {
        private float _element0;
    }
}
