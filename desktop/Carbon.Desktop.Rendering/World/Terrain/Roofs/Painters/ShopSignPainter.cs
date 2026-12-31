// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs.Painters;

/// <summary>A board on two chains under the eave, with the anvil of a smithy or the coin of a store.</summary>
internal static class ShopSignPainter
{
    private static readonly ColorRgba s_iron = new(55, 60, 68, 255);
    private static readonly ColorRgba s_coin = new(238, 160, 52, 255);
    private static readonly ColorRgba s_coinLight = new(255, 214, 110, 255);

    /// <summary>Draws the sign hanging from <paramref name="eave"/> and returns how many quads it took.</summary>
    public static int Draw(GeometryBatch? batch, RoofEmblem emblem, float cx, float eave, float alpha)
    {
        float top = eave + 6f;
        ColorRgba iron = s_iron.WithAlphaFactor(alpha);
        batch?.Fill(cx - 8f, eave, 1f, 7f, iron);
        batch?.Fill(cx + 7f, eave, 1f, 7f, iron);
        batch?.Fill(cx - 12f, top - 1f, 24f, 16f, FacadeRenderer.Outline.WithAlphaFactor(alpha));
        batch?.Fill(cx - 11f, top, 22f, 14f, FacadeRenderer.Beam.WithAlphaFactor(alpha));
        batch?.Fill(cx - 11f, top, 22f, 1f, FacadeRenderer.WallLight.WithAlphaFactor(alpha));
        if (emblem == RoofEmblem.Anvil)
        {
            ColorRgba stone = FacadeRenderer.Stone.WithAlphaFactor(alpha);
            batch?.Fill(cx - 7f, top + 3f, 14f, 3f, stone);
            batch?.Fill(cx - 3f, top + 6f, 6f, 3f, stone);
            batch?.Fill(cx - 5f, top + 9f, 10f, 2f, stone);
            return 8;
        }

        ColorRgba coin = s_coin.WithAlphaFactor(alpha);
        batch?.Fill(cx - 3f, top + 2f, 6f, 10f, coin);
        batch?.Fill(cx - 5f, top + 4f, 10f, 6f, coin);
        batch?.Fill(cx - 3f, top + 4f, 6f, 6f, s_coinLight.WithAlphaFactor(alpha));
        batch?.Fill(cx - 1f, top + 4f, 2f, 6f, coin);
        return 9;
    }
}
