// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>A flat clay roof: a parapet lit from the upper left around a sunken deck, and what lies on it.</summary>
internal static class FlatRoofPainter
{
    public static void Draw(GeometryBatch batch, in RoofPalette p, RectangleF roof, float alpha, bool snowed)
    {
        float left = roof.X;
        float top = roof.Y;
        float w = roof.Width;
        float h = roof.Height;

        // The wall's shadow falls into the deck along the top and left.
        batch.Fill(left, top, w, h, p.Light);
        batch.Fill(left, top, w, 3f, p.Crest);
        batch.Fill(left, top, 3f, h, p.Crest);
        batch.Fill(left + 6f, top + 6f, w - 12f, h - 12f, p.Dark);
        batch.Fill(left + 6f, top + 6f, w - 12f, 5f, p.Fascia);
        batch.Fill(left + 6f, top + 11f, 4f, h - 17f, p.Fascia);
        batch.Fill(left + 6f, top + h - 7f, w - 12f, 1f, p.Crest);
        batch.Fill(left + w - 7f, top + 6f, 1f, h - 12f, p.Crest);

        // A hatch with its ladder top, two water spouts, a pair of jars and patches of new clay.
        float hx = left + (w * 0.62f);
        float hy = top + (h * 0.3f);
        batch.Fill(hx - 1f, hy - 1f, 16f, 14f, p.Outline);
        batch.Fill(hx, hy, 14f, 12f, p.Fascia);
        batch.Fill(hx, hy, 14f, 2f, p.Crest);
        batch.Fill(hx + 4f, hy + 2f, 1f, 9f, p.Line);
        batch.Fill(hx + 9f, hy + 2f, 1f, 9f, p.Line);
        batch.Fill(left + 8f, top + h - 2f, 4f, 6f, p.Fascia);
        batch.Fill(left + w - 12f, top + h - 2f, 4f, 6f, p.Fascia);

        float jx = left + 15f;
        float jy = top + h - 22f;
        for (int i = 0; i < 2; i++)
        {
            float x = jx + (i * 9f);
            float y = jy + (i * 3f);
            batch.Fill(x, y + 1f, 8f, 8f, p.Outline);
            batch.Fill(x + 1f, y + 2f, 6f, 6f, p.Line);
            batch.Fill(x + 2f, y + 2f, 3f, 2f, p.Crest);
        }

        for (int i = 0; i < 2; i++)
        {
            float px = left + (w * (i == 0 ? 0.24f : 0.5f));
            float py = top + (h * (i == 0 ? 0.3f : 0.68f));
            batch.Fill(px, py, 14f, 3f, p.Line);
            batch.Fill(px + 5f, py + 3f, 12f, 3f, p.Line);
            batch.Fill(px + 2f, py - 1f, 9f, 1f, p.Light);
        }

        if (snowed)
        {
            RoofSnowPainter.Rim(batch, left, top, w, h, alpha);
        }
    }
}
