// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Items;

/// <summary>
/// How a forged item looks in one level band (one row of <see cref="EnhancementTierStyles"/>, prompt #19). Forge changes
/// the item itself: its metal takes a three-stop ramp (<see cref="Shade"/>, <see cref="Sheen"/>, <see cref="Light"/>),
/// high bands add a rim in <see cref="Accent"/> outside the outline, a light sweep and sparkle pixels. The slot only gets
/// a thin corner frame and the <c>+N</c> badge in <see cref="Accent"/>; rarity stays the slot border.
/// </summary>
/// <param name="Tier">Band number (<c>0</c> = not enhanced).</param>
/// <param name="MinLevel">Lowest enhancement level in this band.</param>
/// <param name="MaxLevel">Highest enhancement level in this band.</param>
/// <param name="NameKey">Localization key of the band name shown in tooltips (<c>enhancement.tier.*</c>).</param>
/// <param name="Accent">Corner frame, badge plate and <c>+N</c> text colour.</param>
/// <param name="Sheen">Middle stop of the metal ramp (transparent keeps the authored colour).</param>
/// <param name="SheenAmount">How strongly the metal takes the ramp (<c>0</c> = keeps its own colours).</param>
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
    /// <summary>Gets the shade stop of the metal ramp (transparent keeps the authored colour).</summary>
    public ColorRgba Shade { get; init; }

    /// <summary>Gets the light stop of the metal ramp.</summary>
    public ColorRgba Light { get; init; }

    /// <summary>Gets the opacity of the rim outside the dark outline (<c>0</c> = no rim).</summary>
    public byte RimAlpha { get; init; }

    /// <summary>Gets the period of the rim's breathing in seconds (<c>0</c> = steady).</summary>
    public float RimBreathSeconds { get; init; }

    /// <summary>Gets whether a light sweep crosses the item.</summary>
    public bool HasSweep => this.SweepPeriod > 0f;

    /// <summary>Gets the recolour applied to the item's own shapes.</summary>
    public ItemArtTint Tint => new(this.Sheen, this.SheenAmount, this.Edge, this.EdgeAmount, 0f, default) { Shade = this.Shade, Light = this.Light };
}
