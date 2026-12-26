// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.World.Terrain.Shores;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>
/// The one cluster of things a household keeps on its flat roof, chosen by where the house stands: a cloth awning, a
/// drying mat, water jars or the hatch of the stair.
/// </summary>
internal static class RoofThingsPainter
{
    private const float Px = ArtPixels.Size;
    private const float Width = 14f * Px;
    private const float Height = 10f * Px;

    private static readonly ColorRgba s_cloth = new(178, 70, 58, 255);
    private static readonly ColorRgba s_stripe = new(236, 220, 180, 255);
    private static readonly ColorRgba s_straw = new(214, 178, 96, 255);
    private static readonly ColorRgba s_weave = new(154, 116, 58, 255);
    private static readonly ColorRgba s_pot = new(168, 84, 52, 255);
    private static readonly ColorRgba s_water = new(92, 140, 164, 255);

    /// <summary>Draws the cluster somewhere on <paramref name="deck"/>; a deck too small for it stays bare.</summary>
    public static void Draw(GeometryBatch batch, in RoofPalette p, RectangleF deck, float alpha)
    {
        if (deck.Width < Width + (2f * Px) || deck.Height < Height + (2f * Px))
        {
            return;
        }

        uint hash = Hash(deck.X, deck.Y);
        float x = deck.X + Px + ((hash >> 8) % 8u / 8f * (deck.Width - Width - (2f * Px)));
        float y = deck.Y + Px + ((hash >> 16) % 4u / 4f * (deck.Height - Height - (2f * Px)));
        switch (hash % 4u)
        {
            case 0u:
                Awning(batch, in p, x, y, alpha);
                break;
            case 1u:
                Mat(batch, in p, x, y, alpha);
                break;
            case 2u:
                Jars(batch, in p, x, y, alpha);
                break;
            default:
                Hatch(batch, in p, x, y);
                break;
        }
    }

    // Striped cloth on two posts, throwing its shade to the lower right.
    private static void Awning(GeometryBatch batch, in RoofPalette p, float x, float y, float alpha)
    {
        batch.Fill(x + (3f * Px), y + (3f * Px), Width - (2f * Px), Height - (3f * Px), p.Dark);
        batch.Fill(x - Px, y - Px, Width - Px, Height - (2f * Px), p.Outline);
        for (int i = 0; i < 4; i++)
        {
            batch.Fill(x + (i * 3f * Px), y, 3f * Px, Height - (4f * Px), ((i & 1) == 0 ? s_cloth : s_stripe).WithAlphaFactor(alpha));
        }

        batch.Fill(x, y + (Height - (5f * Px)), Width - (2f * Px), Px, p.Dark);
        batch.Fill(x, y + Height - (3f * Px), Px, 3f * Px, p.Outline);
        batch.Fill(x + Width - (4f * Px), y + Height - (3f * Px), Px, 3f * Px, p.Outline);
    }

    // A woven mat with peppers laid out on it to dry.
    private static void Mat(GeometryBatch batch, in RoofPalette p, float x, float y, float alpha)
    {
        batch.Fill(x - Px, y - Px, Width + (2f * Px), Height, p.Outline);
        batch.Fill(x, y, Width, Height - (2f * Px), s_straw.WithAlphaFactor(alpha));
        for (int i = 1; i < 4; i++)
        {
            batch.Fill(x, y + (i * 2f * Px), Width, Px, s_weave.WithAlphaFactor(alpha));
        }

        ColorRgba pepper = s_cloth.WithAlphaFactor(alpha);
        batch.Fill(x + (2f * Px), y + Px, 2f * Px, Px, pepper);
        batch.Fill(x + (7f * Px), y + Px, 2f * Px, Px, pepper);
        batch.Fill(x + (10f * Px), y + (3f * Px), 2f * Px, Px, pepper);
        batch.Fill(x + (4f * Px), y + (3f * Px), 2f * Px, Px, pepper);
        batch.Fill(x + (8f * Px), y + (5f * Px), 2f * Px, Px, pepper);
    }

    // Three water jars of different heights, one still open.
    private static void Jars(GeometryBatch batch, in RoofPalette p, float x, float y, float alpha)
    {
        ColorRgba pot = s_pot.WithAlphaFactor(alpha);
        for (int i = 0; i < 3; i++)
        {
            float jx = x + (i * 5f * Px);
            float jy = y + ((i == 1 ? 0f : 2f) * Px);
            float tall = (i == 1 ? 8f : 6f) * Px;
            batch.Fill(jx + (2f * Px), jy + tall, 4f * Px, Px, p.Dark);
            batch.Fill(jx, jy + Px, 5f * Px, tall - (2f * Px), p.Outline);
            batch.Fill(jx + Px, jy, 3f * Px, tall, p.Outline);
            batch.Fill(jx + Px, jy + (2f * Px), 3f * Px, tall - (3f * Px), pot);
            batch.Fill(jx + Px, jy + Px, 3f * Px, Px, i == 1 ? s_water.WithAlphaFactor(alpha) : pot);
            batch.Fill(jx + Px, jy + (2f * Px), Px, 2f * Px, p.Crest);
        }
    }

    // The hatch over the stair, its ladder top standing out of the dark.
    private static void Hatch(GeometryBatch batch, in RoofPalette p, float x, float y)
    {
        batch.Fill(x, y, Width - (2f * Px), Height, p.Outline);
        batch.Fill(x + Px, y + Px, Width - (4f * Px), 2f * Px, p.Crest);
        batch.Fill(x + Px, y + (3f * Px), Width - (4f * Px), Height - (4f * Px), p.Fascia);
        batch.Fill(x + (3f * Px), y - (2f * Px), Px, Height - Px, p.Light);
        batch.Fill(x + (8f * Px), y - (2f * Px), Px, Height - Px, p.Light);
        for (int i = 0; i < 3; i++)
        {
            batch.Fill(x + (3f * Px), y + (i * 3f * Px), 5f * Px, Px, p.Light);
        }
    }

    private static uint Hash(float x, float y)
    {
        unchecked
        {
            uint h = ((uint)(int)x * 374761393u) ^ ((uint)(int)y * 668265263u);
            h = (h ^ (h >> 13)) * 1274126177u;
            return h ^ (h >> 16);
        }
    }
}
