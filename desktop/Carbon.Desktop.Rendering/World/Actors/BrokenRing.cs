// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>A ring on the water broken into runs of light, one art pixel thick.</summary>
internal static class BrokenRing
{
    /// <summary>The number of runs the ring is broken into.</summary>
    public const int Runs = 7;

    public static void Draw(GeometryBatch batch, Vector2 centre, float rx, float ry, ColorRgba color, float turn)
    {
        for (int i = 0; i < Runs; i++)
        {
            PixelGround.Arc(batch, centre, rx, ry, turn + (i * (MathF.Tau / Runs)), 0.45f, color);
        }
    }
}
