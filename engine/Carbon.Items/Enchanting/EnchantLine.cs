// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Enchanting;

/// <summary>One enchantment line on an item: which enchant (<c>enchantments.json</c> numeric id) at which rank (I..V).</summary>
/// <param name="EnchantId">Enchant id (<c>0</c> = no line).</param>
/// <param name="Rank">Rank <c>1..5</c>.</param>
public readonly record struct EnchantLine(byte EnchantId, byte Rank)
{
    /// <summary>Gets a value indicating whether this is an empty line.</summary>
    public bool IsEmpty => this.EnchantId == 0;
}
