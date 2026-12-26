// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Underground;

/// <summary>The flame of a soul brazier, in the colour of the light it gives: deep at the rim, near white at the core.</summary>
internal static class SoulFlame
{
    /// <summary>Gets the four colours of a soul flame from the outside in.</summary>
    public static void LayersOf(ColorRgba light, Span<ColorRgba> layers)
    {
        layers[0] = Mix(light, new ColorRgba(0, 0, 0), 0.4f);
        layers[1] = light;
        layers[2] = Mix(light, new ColorRgba(255, 255, 255), 0.55f);
        layers[3] = Mix(light, new ColorRgba(255, 255, 255), 0.88f);
    }

    /// <summary>Draws the flame whose lower edge sits at <paramref name="foot"/>.</summary>
    public static void Draw(GeometryBatch batch, Vector2 foot, float cell, float time, float seed, bool still, ColorRgba light)
    {
        Span<ColorRgba> layers = stackalloc ColorRgba[4];
        LayersOf(light, layers);
        PixelFlame.Draw(batch, FlameShape.RiftTorch, foot, cell, PixelFlame.PictureAt(time, seed, still), lean: false, low: false, layers);
    }

    private static ColorRgba Mix(ColorRgba from, ColorRgba to, float share) =>
        new(
            (byte)float.Lerp(from.R, to.R, share),
            (byte)float.Lerp(from.G, to.G, share),
            (byte)float.Lerp(from.B, to.B, share));
}
