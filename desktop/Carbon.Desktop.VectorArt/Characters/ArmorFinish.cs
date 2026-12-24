// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Enchanting;

namespace Carbon.Desktop.VectorArt.Characters;

/// <summary>
/// The colours of a worn piece: its art, its forge band and its enchant aura.
/// </summary>
internal static class ArmorFinish
{
    internal static (ColorRgba Main, ColorRgba Trim) ResolveColors(
        ushort itemId,
        IVectorArtLibrary? art,
        ColorRgba defaultPrimary,
        ColorRgba defaultTrim,
        byte forgeLevel = 0)
    {
        ItemArtTint forge = PieceTint(forgeLevel);
        if (art is not null && art.TryGetItem(itemId, out CompiledItemVectorArt? itemArt) && itemArt.ArmorPrimaryColor.A > 0)
        {
            return (
                forge.ApplyFill(itemArt.ArmorPrimaryColor),
                forge.ApplyFill(itemArt.ArmorTrimColor.A > 0 ? itemArt.ArmorTrimColor : itemArt.AccentColor));
        }

        return (forge.ApplyFill(defaultPrimary), forge.ApplyFill(defaultTrim));
    }

    // Prompt #19: forge recolours a worn piece like its icon (the band's metal tint).
    internal static ItemArtTint PieceTint(byte forgeLevel) =>
        forgeLevel == 0 ? ItemArtTint.None : EnhancementTierStyles.Get(forgeLevel).Tint;

    // Prompt #19: an enchanted piece is outlined in its pulsing aura colour; a forged one gets the band's bright edge.
    internal static ColorRgba PieceOutline(byte forgeLevel, byte glow, float fxTime, float hitFlash)
    {
        EnchantGlow aura = EnchantGlow.Unpack(glow);
        if (aura.Lines > 0)
        {
            ColorRgba c = EnchantAuraStyles.GetColour(aura.Kind, fxTime);
            float pulse = 0.5f + (0.5f * MathF.Sin(fxTime * 3f));
            ColorRgba core = EnchantAuraStyles.Core(c);
            return HitFlash.Apply(
                new ColorRgba((byte)(c.R + ((core.R - c.R) * pulse)), (byte)(c.G + ((core.G - c.G) * pulse)), (byte)(c.B + ((core.B - c.B) * pulse)), 255),
                hitFlash * 0.45f);
        }

        return HitFlash.Apply(forgeLevel == 0 ? RigSpace.Outline : EnhancementTierStyles.Get(forgeLevel).Tint.ApplyOutline(RigSpace.Outline), hitFlash * 0.45f);
    }
}
