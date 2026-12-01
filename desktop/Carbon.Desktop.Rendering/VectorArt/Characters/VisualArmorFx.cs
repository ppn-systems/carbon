// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Enchanting;

namespace Carbon.Desktop.Rendering.VectorArt.Characters;

/// <summary>
/// Forge level and packed enchant glow (<see cref="EnchantGlow"/>) of each worn armour piece, so the rig can draw the
/// forge sheen on the armour itself and an aura-coloured outline around it (prompt #19). Filled for the local player,
/// whose inventory is known; other players' spawn and equipment packets carry no per-armour level, so theirs is empty.
/// </summary>
/// <param name="HeadLevel">Head piece forge level.</param>
/// <param name="HeadGlow">Head piece packed glow.</param>
/// <param name="ChestLevel">Chest piece forge level.</param>
/// <param name="ChestGlow">Chest piece packed glow.</param>
/// <param name="LegsLevel">Legs piece forge level.</param>
/// <param name="LegsGlow">Legs piece packed glow.</param>
/// <param name="FeetLevel">Feet piece forge level.</param>
/// <param name="FeetGlow">Feet piece packed glow.</param>
public readonly record struct VisualArmorFx(
    byte HeadLevel = 0,
    byte HeadGlow = 0,
    byte ChestLevel = 0,
    byte ChestGlow = 0,
    byte LegsLevel = 0,
    byte LegsGlow = 0,
    byte FeetLevel = 0,
    byte FeetGlow = 0)
{
    /// <summary>Gets the glow of the piece with the most enchant lines (the chest wins ties), for the motes around the body.</summary>
    public EnchantGlow Strongest
    {
        get
        {
            EnchantGlow best = EnchantGlow.Unpack(this.ChestGlow);
            best = Pick(best, EnchantGlow.Unpack(this.HeadGlow));
            best = Pick(best, EnchantGlow.Unpack(this.LegsGlow));
            return Pick(best, EnchantGlow.Unpack(this.FeetGlow));
        }
    }

    private static EnchantGlow Pick(EnchantGlow a, EnchantGlow b) => b.Lines > a.Lines ? b : a;
}
