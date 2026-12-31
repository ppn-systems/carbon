// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Definitions;

namespace Carbon.Items.Enchanting;

/// <summary>Where an enchant may roll: the item kinds, the slots, whether only ranged weapons, and the lowest tier.</summary>
internal sealed class EnchantFit
{
    private readonly EquipmentSlotKind[] _slots;

    /// <summary>Initializes a new instance of the <see cref="EnchantFit"/> class.</summary>
    public EnchantFit(EnchantTargets appliesTo, EquipmentSlotKind[] slots, bool rangedOnly, int minItemTier)
    {
        this.AppliesTo = appliesTo;
        _slots = slots;
        this.RangedOnly = rangedOnly;
        this.MinItemTier = minItemTier;
    }

    /// <summary>Gets the item kinds.</summary>
    public EnchantTargets AppliesTo { get; }

    /// <summary>Gets the equipment slots it is limited to (empty = any).</summary>
    public ReadOnlyMemory<EquipmentSlotKind> Slots => _slots;

    /// <summary>Gets whether only bows and staffs take it.</summary>
    public bool RangedOnly { get; }

    /// <summary>Gets the lowest item tier.</summary>
    public int MinItemTier { get; }

    /// <summary>Gets whether <paramref name="item"/>, enchantable as <paramref name="kind"/>, of <paramref name="itemTier"/> is such a place.</summary>
    public bool Allows(ItemArchetype item, EnchantTargets kind, int itemTier)
    {
        if (kind == EnchantTargets.None || (this.AppliesTo & kind) == 0 || itemTier < this.MinItemTier)
        {
            return false;
        }

        if (this.RangedOnly && !(item.ProjectileSpeed > 0f))
        {
            return false;
        }

        ReadOnlySpan<EquipmentSlotKind> slots = _slots;
        return slots.IsEmpty || slots.IndexOf(item.EquipSlot) >= 0;
    }
}
