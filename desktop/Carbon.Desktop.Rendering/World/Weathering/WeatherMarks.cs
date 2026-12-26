// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Weathering;

/// <summary>What the weather leaves that is drawn every frame, in the order it lies over the ground.</summary>
internal sealed class WeatherMarks
{
    /// <summary>Gets the puddles.</summary>
    public PuddleLayer Puddles { get; } = new();

    /// <summary>Draws what lies flat on the ground, before the shades of the sky so that every shade falls on it.</summary>
    public void DrawGround(
        GeometryBatch batch, ChunkWorld2D world, in RectangleF view, in SkyFrame sky, ColorRgba skyTint)
    {
        this.Puddles.Follow(world, sky.Ground.Puddles);
        this.Puddles.Draw(batch, in view, skyTint, sky.ReduceMotion || !sky.Rich ? 0f : sky.Time);
    }
}
