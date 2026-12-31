// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Compiled.Rigs;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Desktop.VectorArt.Rendering.Rigs;
using Carbon.Desktop.VectorArt.Rendering.Shapes;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Enchanting;

namespace Carbon.Desktop.VectorArt.Characters.Armor;

/// <summary>
/// How a worn piece looks: its cut and colours from the item's art, its forge band and its enchant aura.
/// </summary>
internal static class ArmorFinish
{
    // The values of a set: the helmet reads brightest, the chest is the base, legs and boots step down.
    internal const float HeadValue = 1.14f;
    internal const float ChestValue = 1f;
    internal const float LegsValue = 0.82f;
    internal const float FeetValue = 0.70f;

    internal static ArmourStyle StyleOf(ushort itemId, IVectorArtLibrary? art) =>
        itemId != 0 && art is not null && art.TryGetItem(itemId, out CompiledItemVectorArt? item) ? item.ArmorStyle : ArmourStyle.None;

    /// <summary>
    /// Gets the colours of a worn piece: the item's own, or the slot's defaults where its art gives none, stepped to the
    /// slot's <paramref name="value"/> and tinted by the forge band.
    /// </summary>
    internal static PartColours Colours(
        ushort itemId,
        IVectorArtLibrary? art,
        float value,
        ColorRgba defaultPrimary,
        ColorRgba defaultTrim,
        byte forgeLevel = 0)
    {
        ColorRgba main = defaultPrimary;
        ColorRgba trim = defaultTrim;
        ColorRgba second = default;
        if (art is not null && art.TryGetItem(itemId, out CompiledItemVectorArt? item) && item.ArmorPrimaryColor.A > 0)
        {
            main = item.ArmorPrimaryColor;
            trim = item.ArmorTrimColor.A > 0 ? item.ArmorTrimColor : item.AccentColor;
            second = item.ArmorSecondaryColor;
        }

        ItemArtTint forge = PieceTint(forgeLevel);
        main = forge.ApplyFill(Step(main, value));
        second = second.A > 0 ? forge.ApplyFill(Step(second, value)) : ShadeRamp.For(main).Bottom;
        return new PartColours(main, forge.ApplyFill(trim), second, ShadeRamp.For(main).Top, ShadeRamp.For(main).Bottom);
    }

    // Prompt #19: forge recolours a worn piece like its icon (the band's metal tint).
    internal static ItemArtTint PieceTint(byte forgeLevel) =>
        forgeLevel == 0 ? ItemArtTint.None : EnhancementTierStyles.Get(forgeLevel).Tint;

    /// <summary>The outline of a worn piece is always the dark ink: forge and enchant colours never replace it.</summary>
    internal static ColorRgba PieceOutline(float hitFlash) => HitFlash.Apply(RigInk.Outline, hitFlash * 0.45f);

    /// <summary>Gets the pulsing colour an enchanted piece carries on its lit edge, or transparent for a plain one.</summary>
    internal static ColorRgba AuraLight(byte glow, float fxTime)
    {
        EnchantGlow aura = EnchantGlow.Unpack(glow);
        if (aura.Lines == 0)
        {
            return default;
        }

        ColorRgba c = EnchantAuraStyles.GetColour(aura.Kind, fxTime);
        float pulse = 0.5f + (0.5f * System.MathF.Sin(fxTime * 3f));
        ColorRgba core = EnchantAuraStyles.Core(c);
        return ColorRgba.MixOpaque(c, core, pulse);
    }

    // Above 1 the colour is lifted toward white by the excess; below 1 it is darkened.
    private static ColorRgba Step(ColorRgba c, float value) => value >= 1f
        ? new ColorRgba(Lift(c.R, value - 1f), Lift(c.G, value - 1f), Lift(c.B, value - 1f), c.A)
        : new ColorRgba((byte)(c.R * value), (byte)(c.G * value), (byte)(c.B * value), c.A);

    private static byte Lift(byte channel, float amount) => (byte)(channel + ((255 - channel) * amount));
}
