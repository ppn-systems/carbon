// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Enchanting;

namespace Carbon.Desktop.Rendering.VectorArt.Items;

/// <summary>
/// The enchant aura table (prompt #19): its colour by dominant category (offense crimson, defense azure, utility
/// emerald, mixed shifting through all three) and its strength by line count (outline opacity and the number of rune
/// motes orbiting the item). Lookups never allocate.
/// </summary>
internal static class EnchantAuraStyles
{
    /// <summary>Offense aura.</summary>
    public static readonly ColorRgba Crimson = new(236, 64, 72, 255);

    /// <summary>Defense aura.</summary>
    public static readonly ColorRgba Azure = new(64, 156, 255, 255);

    /// <summary>Utility aura.</summary>
    public static readonly ColorRgba Emerald = new(46, 204, 113, 255);

    /// <summary>Seconds a mixed aura takes to shift through crimson, azure and emerald.</summary>
    public const float MixedCycleSeconds = 4.5f;

    private static readonly byte[] s_motes = [0, 2, 3, 4, 6];

    /// <summary>Gets the aura colour of <paramref name="kind"/> at <paramref name="time"/> seconds (only mixed moves).</summary>
    /// <param name="kind">Dominant category.</param>
    /// <param name="time">Animation clock in seconds.</param>
    /// <returns>The colour (transparent for <see cref="EnchantAuraKind.None"/>).</returns>
    public static ColorRgba GetColour(EnchantAuraKind kind, float time) => kind switch
    {
        EnchantAuraKind.Offense => Crimson,
        EnchantAuraKind.Defense => Azure,
        EnchantAuraKind.Utility => Emerald,
        EnchantAuraKind.Mixed => Shift(time),
        EnchantAuraKind.None => ColorRgba.Transparent,
        _ => ColorRgba.Transparent,
    };

    /// <summary>Gets the bright core colour of a mote or the orbiting light of <paramref name="aura"/>.</summary>
    /// <param name="aura">Aura colour.</param>
    /// <returns>The colour lifted halfway to white.</returns>
    public static ColorRgba Core(ColorRgba aura) =>
        new((byte)((aura.R + 255) / 2), (byte)((aura.G + 255) / 2), (byte)((aura.B + 255) / 2), aura.A);

    /// <summary>Gets how many rune motes orbit an item with <paramref name="lines"/> enchant lines.</summary>
    /// <param name="lines">Line count.</param>
    /// <returns>0, 2, 3, 4 or 6.</returns>
    public static int GetMoteCount(int lines) => s_motes[Math.Clamp(lines, 0, s_motes.Length - 1)];

    /// <summary>Gets the aura outline opacity for <paramref name="lines"/> enchant lines (<c>0</c> without lines).</summary>
    /// <param name="lines">Line count.</param>
    /// <returns>Opacity factor in <c>0..1</c>.</returns>
    public static float GetIntensity(int lines) => lines <= 0 ? 0f : MathF.Min(1f, 0.5f + (0.12f * lines));

    private static ColorRgba Shift(float time)
    {
        float wrapped = time / MixedCycleSeconds % 1f;
        float phase = (wrapped < 0f ? wrapped + 1f : wrapped) * 3f;
        int from = (int)phase;
        float t = phase - from;
        t = t * t * (3f - (2f * t));
        ColorRgba a = from switch { 0 => Crimson, 1 => Azure, _ => Emerald };
        ColorRgba b = from switch { 0 => Azure, 1 => Emerald, _ => Crimson };
        return new ColorRgba(
            (byte)(a.R + ((b.R - a.R) * t)),
            (byte)(a.G + ((b.G - a.G) * t)),
            (byte)(a.B + ((b.B - a.B) * t)),
            255);
    }
}
