// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Fishing;

/// <summary>The catch: the fish, drawn from its item art, leaps from the water into the fisher's hands, shedding drops.</summary>
internal static class FishingCatchPainter
{
    private const float FishSize = 18f;
    private const int Drops = 5;
    private static readonly ColorRgba s_drop = new(186, 222, 255, 235);

    public static void Draw(GeometryBatch batch, CompiledItemVectorArt fish, Vector2 water, Vector2 hands, float leap, bool detailed)
    {
        Vector2 at = FishingFloat.Leap(water, hands, leap);
        // Nose first on the way up, level as it lands.
        float turn = (hands.X >= water.X ? 1f : -1f) * (leap - 0.5f) * 1.6f;
        VectorRigRenderer.DrawItemIcon(batch, fish, at, FishSize, turn);
        if (!detailed)
        {
            return;
        }

        float px = PixelGround.Pixel(batch);
        for (int i = 0; i < Drops; i++)
        {
            float behind = leap - (0.08f * (i + 1));
            if (behind < 0f)
            {
                break;
            }

            Vector2 drop = FishingFloat.Leap(water, hands, behind) + new Vector2((i % 2 * 6f) - 3f, (leap - behind) * 30f);
            PixelGround.Block(batch, px, (int)MathF.Round(drop.X / px), (int)MathF.Round(drop.Y / px), 1, 1, s_drop);
        }
    }
}
