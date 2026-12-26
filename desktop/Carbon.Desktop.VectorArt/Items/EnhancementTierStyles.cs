// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Items;

/// <summary>
/// The forge band table: thresholds and the item recolour, frame and badge colours of <c>+1..+10</c> items, used by every
/// item icon (slots, tooltips, the forge) and the held weapon. Lookups and the <c>+N</c> badge strings never allocate.
/// </summary>
internal static class EnhancementTierStyles
{
    /// <summary>Highest enhancement level with its own badge string.</summary>
    public const byte MaxLevel = 10;

    private static readonly EnhancementTierStyle s_none = new(0, 0, 0, string.Empty, new ColorRgba(224, 202, 152, 255), default, 0f, default, 0f, 0f, 0);

    /// <summary>
    /// Band rows in ascending level order (data, not scattered constants): +1..+3 only brighten the light parts of the
    /// metal, +4..+6 are tempered steel blue with a faint rim, +7..+8 violet with a stronger rim and a slow light sweep, +9
    /// amber, +10 gold with a breathing rim, a quicker sweep and three sparkle pixels. A rim shows whatever the item is
    /// made of, so a forged one is told apart even with no metal to recolour. Outlines stay as authored in every band.
    /// </summary>
    private static readonly EnhancementTierStyle[] s_tiers =
    [
        new(1, 1, 3, "enhancement.tier.honed", new ColorRgba(214, 224, 238, 255), default, 1f, default, 0f, 0f, 0)
        {
            Light = new ColorRgba(248, 252, 255, 255),
        },
        new(2, 4, 6, "enhancement.tier.tempered", new ColorRgba(128, 182, 255, 255), new ColorRgba(111, 160, 232, 255), 1f, default, 0f, 0f, 0)
        {
            Shade = new ColorRgba(46, 74, 120, 255),
            Light = new ColorRgba(214, 232, 255, 255),
            RimAlpha = 110,
        },
        new(3, 7, 8, "enhancement.tier.runed", new ColorRgba(196, 140, 255, 255), new ColorRgba(154, 107, 224, 255), 1f, default, 0f, 3.4f, 0)
        {
            Shade = new ColorRgba(63, 42, 107, 255),
            Light = new ColorRgba(234, 217, 255, 255),
            RimAlpha = 140,
        },
        new(4, 9, 9, "enhancement.tier.exalted", new ColorRgba(255, 178, 72, 255), new ColorRgba(224, 138, 44, 255), 1f, default, 0f, 2.8f, 0)
        {
            Shade = new ColorRgba(107, 52, 16, 255),
            Light = new ColorRgba(255, 224, 168, 255),
            RimAlpha = 190,
        },
        new(5, 10, 10, "enhancement.tier.mythic", new ColorRgba(255, 216, 96, 255), new ColorRgba(242, 190, 58, 255), 1f, default, 0f, 2.2f, 3)
        {
            Shade = new ColorRgba(110, 74, 10, 255),
            Light = new ColorRgba(255, 246, 200, 255),
            RimAlpha = 230,
            RimBreathSeconds = 1.6f,
        },
    ];

    private static readonly string[] s_badges = CreateBadges();

    /// <summary>Gets every tier row, ascending.</summary>
    internal static ReadOnlySpan<EnhancementTierStyle> All => s_tiers;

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
