// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Enchanting;

namespace Carbon.Desktop.Abstractions.World;

/// <summary>
/// Forge level and packed <c>EnchantGlow</c> of each worn armour piece of an actor, as replicated by
/// <c>EntityEnteredViewEvent</c> and <c>EntityEquipmentChangedEvent</c> (ADR-055). All zeros means no effect.
/// </summary>
public readonly record struct ArmorVfx(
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
