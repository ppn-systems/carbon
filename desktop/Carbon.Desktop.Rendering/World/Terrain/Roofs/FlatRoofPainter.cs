// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.World.Terrain.Shores;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>
/// A flat clay roof: a parapet with its lit crest around a deck one value darker, the parapet's shade inside along the
/// top and left, the ends of the roof beams under the south edge, and one cluster of roof things.
/// </summary>
internal static class FlatRoofPainter
{
    private const float Px = ArtPixels.Size;
    private const float Parapet = 4f * Px;
    private const float InnerShade = 3f * Px;
    private const float BeamSize = 2f * Px;
    private const float BeamPitch = 8f * Px;

    public static void Draw(GeometryBatch batch, in RoofPalette p, RectangleF roof, float alpha, in RoofSky sky)
    {
        float left = roof.X;
        float top = roof.Y;
        float w = roof.Width;
        float h = roof.Height;

        // The parapet and its lit crest all round, the deck a value darker inside it.
        batch.Fill(left, top, w, h, p.Crest);
        float x = left + Parapet;
        float y = top + Parapet;
        float deckW = w - (2f * Parapet);
        float deckH = h - (2f * Parapet);
        batch.Fill(x, y, deckW, deckH, p.Dark);

        // The parapet's shade falls into the deck along the top and left.
        batch.Fill(x, y, deckW, InnerShade, p.Fascia);
        batch.Fill(x, y + InnerShade, InnerShade, deckH - InnerShade, p.Fascia);

        for (float beam = left + (BeamPitch * 0.5f); beam + BeamSize <= left + w; beam += BeamPitch)
        {
            batch.Fill(beam, top + h, BeamSize, BeamSize, p.Fascia);
            batch.Fill(beam, top + h, BeamSize, Px, p.Dark);
        }

        RoofThingsPainter.Draw(batch, in p, new RectangleF(x + InnerShade, y + InnerShade, deckW - InnerShade, deckH - InnerShade), alpha);

        if (sky.Snowed)
        {
            RoofSnowPainter.Rim(batch, left, top, w, h, alpha);
        }
    }
}
