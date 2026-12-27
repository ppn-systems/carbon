// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World;

/// <summary>The warm glow at the mouths of caves, going in. The way out is lit by <c>CaveExitDaylight</c>.</summary>
internal static class CavePortalLights
{
    public static void Collect(
        List<PointLight> lights,
        ReadOnlySpan<(int Tx, int Ty)> entrances,
        float tileSize,
        in ViewBounds view,
        bool collectLights)
    {
        if (!collectLights)
        {
            return;
        }

        ViewBounds reach = view.Grown(192f);
        for (int i = 0; i < entrances.Length; i++)
        {
            (int tx, int ty) = entrances[i];
            float wx = (tx + 0.5f) * tileSize;
            float wy = (ty + 0.5f) * tileSize;
            if (reach.Holds(new Vector2(wx, wy)))
            {
                lights.Add(new PointLight(new Vector2(wx + 8f, wy), 92f, new ColorRgba(255, 180, 100), 0.72f));
            }
        }
    }
}
