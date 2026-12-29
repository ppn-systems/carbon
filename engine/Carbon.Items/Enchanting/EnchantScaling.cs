// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Enchanting;

/// <summary>
/// What a line grants on the piece that carries it (ADR-052): the health and mana lines grow with the level the piece asks
/// for, every other line grants its value as it stands.
/// </summary>
public static class EnchantScaling
{
    /// <summary>Gets whether what <paramref name="effect"/> grants grows with the item's required level.</summary>
    public static bool GrowsWithItemLevel(EnchantEffect effect) => effect is EnchantEffect.HealthPerItemLevel or EnchantEffect.ManaPerItemLevel;

    /// <summary>Gets what <paramref name="value"/> of <paramref name="effect"/> grants.</summary>
    /// <param name="effect">The hook the line feeds.</param>
    /// <param name="value">The line's value, or the sum of the values of one item's lines of this effect.</param>
    /// <param name="requiredLevel">The item's required level.</param>
    public static float Value(EnchantEffect effect, float value, int requiredLevel) =>
        GrowsWithItemLevel(effect) ? value * (requiredLevel + 4f) : value;
}
