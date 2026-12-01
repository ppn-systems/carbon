// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.VectorArt.Items;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Hud.Crafting;

/// <summary>
/// How a forged item looks in one level band (one row of <see cref="EnhancementTierStyles"/>, prompt #19). Forge changes
/// the item itself: its metal takes the <see cref="Sheen"/> colour and its outlines the <see cref="Edge"/> highlight,
/// high bands add a light sweep across the item and sparkle pixels. The slot only gets a thin corner frame and the
/// <c>+N</c> badge in <see cref="Accent"/>; rarity stays the slot border.
/// </summary>
/// <param name="Tier">Band number (<c>0</c> = not enhanced).</param>
/// <param name="MinLevel">Lowest enhancement level in this band.</param>
/// <param name="MaxLevel">Highest enhancement level in this band.</param>
/// <param name="NameKey">Localization key of the band name shown in tooltips (<c>enhancement.tier.*</c>).</param>
/// <param name="Accent">Corner frame, badge plate and <c>+N</c> text colour.</param>
/// <param name="Sheen">Metal tint of the item.</param>
/// <param name="SheenAmount">How strongly the item takes <see cref="Sheen"/> (<c>0</c> = keeps its own colours).</param>
/// <param name="Edge">Outline highlight colour.</param>
/// <param name="EdgeAmount">How strongly outlines take <see cref="Edge"/>.</param>
/// <param name="SweepPeriod">Seconds between light sweeps across the item (<c>0</c> = none).</param>
/// <param name="Sparkles">Sparkle pixels twinkling on the item (<c>0</c> = none).</param>
internal readonly record struct EnhancementTierStyle(
    byte Tier,
    byte MinLevel,
    byte MaxLevel,
    string NameKey,
    ColorRgba Accent,
    ColorRgba Sheen,
    float SheenAmount,
    ColorRgba Edge,
    float EdgeAmount,
    float SweepPeriod,
    byte Sparkles)
{
    /// <summary>Gets whether a light sweep crosses the item.</summary>
    public bool HasSweep => this.SweepPeriod > 0f;

    /// <summary>Gets the recolour applied to the item's own shapes.</summary>
    public ItemArtTint Tint => new(this.Sheen, this.SheenAmount, this.Edge, this.EdgeAmount, 0f, default);
}
