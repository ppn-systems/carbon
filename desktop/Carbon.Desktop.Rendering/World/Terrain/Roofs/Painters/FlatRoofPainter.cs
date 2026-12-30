// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Terrain.Marks;
using Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs.Painters;

/// <summary>
/// A flat clay roof: a deck inside a parapet with its lit crest along every edge the roof ends at, the parapet's shade
/// inside along the top and left, the ends of the roof beams under the south edge, and the things <see cref="DeckLayout"/> laid on it.
/// </summary>
internal static class FlatRoofPainter
{
    private const float Px = ArtPixels.Size;

    /// <summary>UI: the width of a parapet.</summary>
    internal const float Parapet = 4f * Px;

    /// <summary>UI: the width of the shade a parapet throws into the deck.</summary>
    internal const float InnerShade = 3f * Px;

    private const float BeamSize = 2f * Px;
    private const float BeamPitch = 8f * Px;

    /// <summary>Draws the roof of a rectangular room with <paramref name="things"/> on it.</summary>
    public static void Draw(
        GeometryBatch batch,
        in RoofPalette p,
        RectangleF roof,
        ReadOnlySpan<DeckThing> things,
        float alpha,
        in RoofSky sky)
    {
        Piece(batch, in p, roof, SnowEdge.All);

        foreach (ref readonly DeckThing thing in things)
        {
            _ = HouseThingPainter.Draw(batch, thing.Art, thing.X, thing.Y, alpha);
        }

        if (sky.Snowed)
        {
            RoofSnowPainter.Rim(batch, roof.X, roof.Y, roof.Width, roof.Height, alpha);
        }
    }

    /// <summary>Draws a piece of a deck that ends at the edges named in <paramref name="open"/> and goes on at the others.</summary>
    public static void Piece(GeometryBatch batch, in RoofPalette p, RectangleF piece, SnowEdge open)
    {
        float left = piece.X;
        float top = piece.Y;
        float w = piece.Width;
        float h = piece.Height;
        float rimTop = (open & SnowEdge.Top) != 0 ? MathF.Min(Parapet, h) : 0f;
        float rimLeft = (open & SnowEdge.Left) != 0 ? Parapet : 0f;
        float x = left + rimLeft;
        float y = top + rimTop;
        float deckW = w - rimLeft - ((open & SnowEdge.Right) != 0 ? Parapet : 0f);
        float deckH = h - rimTop - ((open & SnowEdge.Bottom) != 0 ? MathF.Min(Parapet, h - rimTop) : 0f);

        // The crest under the whole piece shows where the roof ends, the deck a value darker inside it.
        if (open != SnowEdge.None)
        {
            batch.Fill(left, top, w, h, p.Crest);
        }

        if (deckH <= 0f)
        {
            return;
        }

        batch.Fill(x, y, deckW, deckH, p.Dark);

        // The parapet's shade falls into the deck along the top and left.
        float under = 0f;
        if (rimTop > 0f)
        {
            under = MathF.Min(InnerShade, deckH);
            batch.Fill(x, y, deckW, under, p.Fascia);
        }

        if (rimLeft > 0f && deckH > under)
        {
            batch.Fill(x, y + under, InnerShade, deckH - under, p.Fascia);
        }

        if ((open & SnowEdge.Bottom) == 0)
        {
            return;
        }

        for (float beam = left + (BeamPitch * 0.5f); beam + BeamSize <= left + w; beam += BeamPitch)
        {
            batch.Fill(beam, top + h, BeamSize, BeamSize, p.Fascia);
            batch.Fill(beam, top + h, BeamSize, Px, p.Dark);
        }
    }
}
