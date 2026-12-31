// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Props;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Sky.Motes;

/// <summary>Sparks that rise from crystals and shrines, and the light they give at night.</summary>
internal static class CrystalMotePainter
{
    private const float Margin = 96f;

    private static readonly ColorRgba s_crystalMote = new(0x7D, 0xD3, 0xFC, 0xD7);
    private static readonly ColorRgba s_shrineMote = new(0xC4, 0xB5, 0xFD, 0xD7);
    private static readonly ColorRgba s_crystalLight = new(0x6E, 0xD7, 0xFF);

    public static void Paint(ICellCanvas canvas, ChunkWorld2D world, List<PointLight> lights, in SkyView view, in ShrineView spentShrines)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(lights);
        RectangleF bounds = view.Bounds;
        foreach (Chunk2D chunk in world.Chunks.Active)
        {
            chunk.GetBounds(view.TileSize, out float minX, out float minY, out float maxX, out float maxY);
            if (maxX + Margin < bounds.X || minX - Margin > bounds.X + bounds.Width || maxY + Margin < bounds.Y || minY - Margin > bounds.Y + bounds.Height)
            {
                continue;
            }

            for (int i = 0; i < chunk.Props.Count; i++)
            {
                MapProp prop = chunk.Props[i];
                if (!prop.Destructibility.IsDestroyed &&
                    !SpentShrines.Holds(in spentShrines, in prop, view.TileSize) &&
                    prop.Type is MapPropKind.CrystalCluster or MapPropKind.GlacialCrystal or MapPropKind.AncientShrine &&
                    prop.WorldPositionX + Margin >= bounds.X && prop.WorldPositionX - Margin <= bounds.X + bounds.Width &&
                    prop.WorldPositionY + Margin >= bounds.Y && prop.WorldPositionY - Margin <= bounds.Y + bounds.Height)
                {
                    Sparks(canvas, lights, in view, in prop);
                }
            }
        }
    }

    private static void Sparks(ICellCanvas canvas, List<PointLight> lights, in SkyView view, in MapProp prop)
    {
        bool shrine = prop.Type == MapPropKind.AncientShrine;
        ColorRgba color = shrine ? s_shrineMote : s_crystalMote;
        float reach = shrine ? 22f : 15f;
        float px = prop.WorldPositionX;
        float py = prop.WorldPositionY;
        float phase = (px * 0.05f) + (py * 0.03f);
        for (int m = 0; m < 2; m++)
        {
            float cycle = ((view.Time * 0.55f) + (m * 0.5f) + phase) % 1f;
            float x = px + (MathF.Sin((cycle * 5.2f) + m + phase) * 8f);
            float y = py - 8f - (cycle * reach);

            // A spark is large as it leaves and one cell as it dies.
            int size = cycle < 0.45f || shrine ? 2 : 1;
            canvas.Fill(view.CellOf(x), view.CellOf(y), size, size, color.WithAlpha((byte)(color.A * (1f - cycle))));
        }

        if (view.Night > 0.1f)
        {
            float pulse = 0.88f + (0.12f * MathF.Sin((view.Time * 2.5f) + phase));
            lights.Add(new PointLight(
                new Vector2(px, py - 8f),
                (shrine ? 140f : 105f) * pulse,
                shrine ? s_shrineMote.WithAlpha(byte.MaxValue) : s_crystalLight,
                (0.45f + (0.4f * view.Night)) * pulse));
        }
    }
}
