// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.Rendering.World.Frame;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Composition.Passes;

/// <summary>Lightning and fireworks: what flashes over the lit world, each in a batch only when there is something.</summary>
internal static class StrikePass
{
    public static void Draw(in WorldFrame frame, GeometryBatch batch)
    {
        DrawLightning(in frame, batch);
        DrawFireworks(in frame, batch);
    }

    private static void DrawLightning(in WorldFrame frame, GeometryBatch batch)
    {
        Span<LightningView> strikes = stackalloc LightningView[16];
        int count = frame.World.Lightning.Copy(strikes);
        if (count == 0)
        {
            return;
        }

        batch.Begin(frame.ViewProj);
        for (int i = 0; i < count; i++)
        {
            LightningRenderer.Draw(batch, in strikes[i], frame.TileSize, frame.Feel.ReduceFlashes);
        }

        batch.End();
    }

    private static void DrawFireworks(in WorldFrame frame, GeometryBatch batch)
    {
        Span<FireworkView> shots = stackalloc FireworkView[FireworkLights.Shots];
        int count = frame.World.Season.CopyFireworks(shots);
        if (count == 0)
        {
            return;
        }

        batch.Begin(frame.ViewProj);
        for (int i = 0; i < count; i++)
        {
            FireworkRenderer.Draw(batch, in shots[i], frame.Feel.ReduceFlashes);
        }

        batch.End();
    }
}
