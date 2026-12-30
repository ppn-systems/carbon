// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Containers;

namespace Carbon.Items.Enchanting;

/// <summary>
/// What other clients need to draw an item's enchant aura: its line count and dominant category. Packed into the
/// one-byte <c>WeaponEnchantLines</c> replication field (lines in bits 0-2, aura kind in bits 4-6), so remote held
/// weapons and loot drops show the same aura colour as the owner's inventory without a wire layout change.
/// </summary>
/// <param name="Lines">Enchant lines (<c>0..</c><see cref="ItemEnchantments.MaxLines"/>).</param>
/// <param name="Kind">Dominant category.</param>
public readonly record struct EnchantGlow(byte Lines, EnchantAuraKind Kind)
{
    /// <summary>Gets an item without enchant lines.</summary>
    public static EnchantGlow None => default;

    /// <summary>Unpacks a replicated <c>WeaponEnchantLines</c> byte.</summary>
    /// <param name="packed">Packed byte.</param>
    /// <returns>The glow (a kind outside the enum reads as <see cref="EnchantAuraKind.Mixed"/>).</returns>
    public static EnchantGlow Unpack(byte packed)
    {
        byte lines = (byte)(packed & 0x07);
        if (lines == 0)
        {
            return None;
        }

        int kind = (packed >> 4) & 0x07;
        return new EnchantGlow(
            lines > ItemEnchantments.MaxLines ? (byte)ItemEnchantments.MaxLines : lines,
            kind is >= (int)EnchantAuraKind.Offense and <= (int)EnchantAuraKind.Mixed ? (EnchantAuraKind)kind : EnchantAuraKind.Mixed);
    }

    /// <summary>Packs this glow into one byte for replication.</summary>
    /// <returns>The packed byte (<c>0</c> without lines).</returns>
    public byte Pack() => this.Lines == 0 ? (byte)0 : (byte)((this.Lines & 0x07) | (((byte)this.Kind & 0x07) << 4));
}
