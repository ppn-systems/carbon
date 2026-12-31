// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.Rendering.World.Frame;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Composition.Passes;

/// <summary>Lightning and fireworks: what flashes over the lit world, each in a batch only when there is something.</summary>
internal static class StrikePass
{
    public static void Draw(in WorldFrame frame, GeometryBatch batch, ILightningSession lightning, ISeasonSession season)
    {
        DrawLightning(in frame, batch, lightning);
        DrawFireworks(in frame, batch, season);
    }

    private static void DrawLightning(in WorldFrame frame, GeometryBatch batch, ILightningSession lightning)
    {
        Span<LightningView> strikes = stackalloc LightningView[16];
        int count = lightning.Copy(strikes);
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

    private static void DrawFireworks(in WorldFrame frame, GeometryBatch batch, ISeasonSession season)
    {
        Span<FireworkView> shots = stackalloc FireworkView[FireworkLights.Shots];
        int count = season.CopyFireworks(shots);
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
