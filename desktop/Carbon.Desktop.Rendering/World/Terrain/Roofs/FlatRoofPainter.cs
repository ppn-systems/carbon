// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.Rendering.World.Terrain.Shores;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>
/// A flat clay roof: a deck inside a parapet with its lit crest along every edge the roof ends at, the parapet's shade
/// inside along the top and left, the ends of the roof beams under the south edge, and its <see cref="DeckThings"/>.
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

    /// <summary>
    /// Draws the roof of a rectangular room; <paramref name="things"/> lie on it, keeping off
    /// <paramref name="covered"/>.
    /// </summary>
    public static void Draw(
        GeometryBatch batch,
        in RoofPalette p,
        RectangleF roof,
        int tiles,
        RectangleF covered,
        ReadOnlySpan<CompiledHouseArt> things,
        float alpha,
        in RoofSky sky)
    {
        Piece(batch, in p, roof, SnowEdge.All);

        float inner = Parapet + InnerShade;
        RectangleF deck = new(roof.X + inner, roof.Y + inner, roof.Width - inner - Parapet, roof.Height - inner - Parapet);
        Span<DeckSpot> spots = stackalloc DeckSpot[DeckThings.Most];
        int count = DeckThings.Place(deck, tiles, covered, default, 0f, 0f, spots[..things.Length]);
        for (int i = 0; i < count; i++)
        {
            _ = HouseThingPainter.Draw(batch, things[i], spots[i].X, spots[i].Y, alpha);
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
