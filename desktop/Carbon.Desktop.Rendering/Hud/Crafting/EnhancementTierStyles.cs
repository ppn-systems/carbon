// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.UiSkin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Hud.Crafting;

/// <summary>
/// The forge band table: thresholds and the item recolour, frame and badge colours of <c>+1..+10</c> items, used by every
/// item icon (slots, tooltips, the forge) and the held weapon. Lookups and the <c>+N</c> badge strings never allocate.
/// </summary>
internal static class EnhancementTierStyles
{
    /// <summary>Highest enhancement level with its own badge string.</summary>
    public const byte MaxLevel = 10;

    private static readonly EnhancementTierStyle s_none = new(0, 0, 0, string.Empty, UiPalette.TextWarm, default, 0f, default, 0f, 0f, 0);

    /// <summary>
    /// Band rows in ascending level order (data, not scattered constants): +1..+3 a subtle bright edge, +4..+6 a cool
    /// steel-blue sheen, +7..+8 a violet sheen with a slow light sweep, +9 amber, +10 radiant gold with a quicker shine
    /// sweep and three sparkle pixels.
    /// </summary>
    private static readonly EnhancementTierStyle[] s_tiers =
    [
        new(1, 1, 3, "enhancement.tier.honed", new ColorRgba(214, 224, 238, 255), default, 0f, new ColorRgba(240, 246, 255, 255), 0.55f, 0f, 0),
        new(2, 4, 6, "enhancement.tier.tempered", new ColorRgba(128, 182, 255, 255), new ColorRgba(146, 192, 255, 255), 0.5f, new ColorRgba(196, 224, 255, 255), 0.6f, 0f, 0),
        new(3, 7, 8, "enhancement.tier.runed", new ColorRgba(196, 140, 255, 255), new ColorRgba(184, 136, 255, 255), 0.58f, new ColorRgba(226, 200, 255, 255), 0.65f, 3.4f, 0),
        new(4, 9, 9, "enhancement.tier.exalted", new ColorRgba(255, 178, 72, 255), new ColorRgba(255, 166, 72, 255), 0.6f, new ColorRgba(255, 216, 150, 255), 0.7f, 2.8f, 0),
        new(5, 10, 10, "enhancement.tier.mythic", new ColorRgba(255, 216, 96, 255), new ColorRgba(255, 210, 96, 255), 0.72f, new ColorRgba(255, 246, 200, 255), 0.8f, 2.2f, 3),
    ];

    private static readonly string[] s_badges = CreateBadges();

    /// <summary>Gets every tier row, ascending.</summary>
    public static ReadOnlySpan<EnhancementTierStyle> All => s_tiers;

    /// <summary>Gets the style of <paramref name="level"/> (levels above 10 use the top tier; 0 is "not enhanced").</summary>
    public static ref readonly EnhancementTierStyle Get(byte level)
    {
        if (level == 0)
        {
            return ref s_none;
        }

        for (int i = 0; i < s_tiers.Length; i++)
        {
            if (level <= s_tiers[i].MaxLevel)
            {
                return ref s_tiers[i];
            }
        }

        return ref s_tiers[^1];
    }

    /// <summary>Gets the cached <c>+N</c> badge text for <paramref name="level"/> (empty for 0).</summary>
    public static string Badge(byte level) => s_badges[Math.Min(level, MaxLevel)];

    private static string[] CreateBadges()
    {
        string[] badges = new string[MaxLevel + 1];
        badges[0] = string.Empty;
        for (int i = 1; i <= MaxLevel; i++)
        {
            badges[i] = "+" + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        return badges;
    }
}
