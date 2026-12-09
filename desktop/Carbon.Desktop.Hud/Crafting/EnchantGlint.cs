// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// The Enchant tab's arcane palette and its pixel four-point star (ADR-052). Enchanted items themselves are drawn with
/// the category-coloured aura (<c>EnchantAura</c>, prompt #19), which replaced the old slot glint.
/// </summary>
internal static class EnchantGlint
{
    /// <summary>Main glint violet.</summary>
    internal static readonly ColorRgba Violet = new(167, 139, 250, 255);

    /// <summary>Star core highlight.</summary>
    internal static readonly ColorRgba Core = new(245, 243, 255, 255);

    /// <summary>Corner tick shade.</summary>
    internal static readonly ColorRgba Deep = new(109, 40, 217, 255);

    /// <summary>Light violet of enchant titles and the ready Enchant button rim.</summary>
    internal static readonly ColorRgba Lavender = new(196, 181, 253, 255);

    /// <summary>Fill of the picked scroll, the active Enchant tab and the Enchant button.</summary>
    internal static readonly ColorRgba Wash = new(52, 36, 92, 245);

    /// <summary>Hovered <see cref="Wash"/>.</summary>
    internal static readonly ColorRgba WashHover = new(92, 64, 150, 245);
}
