// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World;

/// <summary>The glow at the mouths of caves: warm going in, cold coming out.</summary>
internal static class CavePortalLights
{
    public static void Collect(
        List<PointLight> lights,
        ReadOnlySpan<(int Tx, int Ty)> entrances,
        ReadOnlySpan<(int Tx, int Ty)> exits,
        float tileSize,
        float minX,
        float maxX,
        float minY,
        float maxY,
        bool collectLights)
    {
        if (!collectLights)
        {
            return;
        }

        float pad = 192f;
        for (int i = 0; i < entrances.Length; i++)
        {
            (int tx, int ty) = entrances[i];
            float wx = (tx + 0.5f) * tileSize;
            float wy = (ty + 0.5f) * tileSize;
            if (wx >= minX - pad && wx <= maxX + pad && wy >= minY - pad && wy <= maxY + pad)
            {
                lights.Add(new PointLight(new Vector2(wx + 8f, wy), 92f, new ColorRgba(255, 180, 100), 0.72f));
            }
        }

        for (int i = 0; i < exits.Length; i++)
        {
            (int tx, int ty) = exits[i];
            float wx = (tx + 0.5f) * tileSize;
            float wy = (ty + 0.5f) * tileSize;
            if (wx >= minX - pad && wx <= maxX + pad && wy >= minY - pad && wy <= maxY + pad)
            {
                lights.Add(new PointLight(new Vector2(wx, wy + 6f), 135f, new ColorRgba(184, 216, 255), 0.85f));
            }
        }
    }
}
