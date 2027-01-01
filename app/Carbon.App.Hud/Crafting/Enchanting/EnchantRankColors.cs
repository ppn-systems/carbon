// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Hud.Common.Labels;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.Hud.Crafting.Enchanting;

/// <summary>The colour of an enchantment's name by its rank.</summary>
internal static class EnchantRankColors
{
    public static ColorRgba Of(byte rank) => rank switch
    {
        5 => UiPalette.GoldText,
        4 => new ColorRgba(244, 114, 182, 255),
        3 => EnchantGlint.Lavender,
        2 => new ColorRgba(147, 197, 253, 255),
        _ => new ColorRgba(203, 213, 225, 255),
    };
}
