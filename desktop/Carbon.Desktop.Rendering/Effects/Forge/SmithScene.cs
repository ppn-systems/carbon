// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Forge;

/// <summary>One frame of the stage as its painters see it: the shaken canvas, the item on the anvil and the time.</summary>
/// <param name="Canvas">The stage, already nudged by a blow's shake.</param>
/// <param name="Item">The item's picture.</param>
/// <param name="At">Where it stands.</param>
/// <param name="Dip">Cells the item gives under a blow.</param>
/// <param name="Time">Seconds into the phase.</param>
/// <param name="Rim">The forge rim or aura colour around the item; transparent for none.</param>
/// <param name="Style">The player's settings.</param>
internal readonly record struct SmithScene(
    StageCanvas Canvas,
    ItemCells Item,
    SmithAnchors At,
    int Dip,
    float Time,
    ColorRgba Rim,
    StageStyle Style)
{
    /// <summary>Paints the item through <paramref name="shade"/>, <paramref name="rise"/> cells above its place.</summary>
    public void PaintItem<TShade>(in TShade shade, int rise = 0)
        where TShade : struct, ICellShade
    {
        StageCanvas canvas = this.Canvas;
        ItemCellPainter.Paint(in canvas, this.Item, this.At.ItemColumn, this.At.ItemRow + this.Dip - rise, this.Rim, in shade);
    }
}

/// <summary>Small arithmetic the painters share.</summary>
internal static class SmithMath
{
    /// <summary>A fixed scatter in <c>0..1</c> for an index, so effects need no random state.</summary>
    public static float Hash(int index)
    {
        float x = MathF.Sin(index * 12.9898f) * 43758.5453f;
        return x - MathF.Floor(x);
    }

    /// <summary>The share of <paramref name="time"/> passed between <paramref name="from"/> and <paramref name="to"/>.</summary>
    public static float Share(float time, float from, float to) => Math.Clamp((time - from) / (to - from), 0f, 1f);

    public static float EaseOut(float x) => 1f - ((1f - x) * (1f - x));

    public static ColorRgba Blend(ColorRgba from, ColorRgba to, float share)
    {
        float k = Math.Clamp(share, 0f, 1f);
        return new ColorRgba(
            (byte)(from.R + ((to.R - from.R) * k)),
            (byte)(from.G + ((to.G - from.G) * k)),
            (byte)(from.B + ((to.B - from.B) * k)),
            from.A);
    }

    public static ColorRgba Fade(ColorRgba color, float alpha) => color.WithAlpha((byte)(color.A * Math.Clamp(alpha, 0f, 1f)));
}
