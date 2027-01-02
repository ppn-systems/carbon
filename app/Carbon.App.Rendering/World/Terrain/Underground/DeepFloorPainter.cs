// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Rendering.Cells;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.World.Terrain.Shores.Edges;
using Carbon.App.Rendering.World.Terrain.Baking;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;

namespace Carbon.App.Rendering.World.Terrain.Underground;

/// <summary>
/// The floor of each land of the underworld over its ground colour: broad patches of a darker and a paler tone, laid in
/// world space so that they cross tiles and end in ragged lines where two lands meet, and the marks of the land on them: mats of moss with their specks, the ripple lines
/// of a shore that was, slivers of crystal in the stone, the joints of cooled basalt.
/// </summary>
internal static class DeepFloorPainter
{
    private const float Patch = 8f;
    private const float Field = 128f;
    private const float Shake = 18f;
    private const uint ToneSalt = 83u;
    private const uint MarkSalt = 89u;

    private static readonly ColorRgba s_mossDark = new(0x08, 0x1E, 0x20, 0x34);
    private static readonly ColorRgba s_mossPale = new(0x2C, 0x66, 0x54, 0x1E);
    private static readonly ColorRgba s_moss = new(0x2E, 0x72, 0x5A, 0xE0);
    private static readonly ColorRgba s_mossLit = new(0x4E, 0x9E, 0x72, 0xE0);
    private static readonly ColorRgba s_speck = new(0x9C, 0xFF, 0xE0, 0xE8);

    private static readonly ColorRgba s_wetDark = new(0x0C, 0x10, 0x1A, 0x38);
    private static readonly ColorRgba s_sandPale = new(0xA8, 0xA8, 0x9C, 0x16);
    private static readonly ColorRgba s_ripple = new(0xC0, 0xC4, 0xBC, 0x40);
    private static readonly ColorRgba s_rippleShade = new(0x08, 0x0A, 0x12, 0x60);
    private static readonly ColorRgba s_shell = new(0xD8, 0xD4, 0xC4, 0xE0);

    private static readonly ColorRgba s_glassDark = new(0x14, 0x0C, 0x2C, 0x2C);
    private static readonly ColorRgba s_glassPale = new(0x74, 0x5C, 0xB8, 0x16);
    private static readonly ColorRgba s_facet = new(0x84, 0x6C, 0xD0, 0xC0);
    private static readonly ColorRgba s_facetLit = new(0xD4, 0xC4, 0xFF, 0xE0);
    private static readonly ColorRgba s_vein = new(0x6C, 0x50, 0xB4, 0x80);

    private static readonly ColorRgba s_soot = new(0x04, 0x02, 0x03, 0x38);
    private static readonly ColorRgba s_ashPale = new(0x50, 0x3E, 0x3E, 0x10);
    private static readonly ColorRgba s_joint = new(0x02, 0x01, 0x01, 0xB0);
    private static readonly ColorRgba s_jointLit = new(0x44, 0x30, 0x32, 0x80);

    /// <summary>
    /// Paints the floor tile of <paramref name="canvas"/>. Tones and lines take their land from the place they lie on
    /// (<see cref="DeepGround.Under"/>), the single things on the floor from <paramref name="marked"/>, the tile's own.
    /// </summary>
    public static void Paint(in TileCanvas canvas, DeepGround lands, BiomeKind marked)
    {
        ArgumentNullException.ThrowIfNull(lands);
        Patches(in canvas, lands);
        Ripples(in canvas, lands);
        Joints(in canvas, lands);
        if (marked == BiomeKind.GlowcapForest)
        {
            Moss(in canvas);
        }
        else if (marked == BiomeKind.SunlessShore)
        {
            Shell(in canvas);
        }
        else if (marked == BiomeKind.CrystalForest)
        {
            Facets(in canvas);
        }
    }

    // The darker or the paler of the three tones, as a land has it.
    private static ColorRgba ToneOf(BiomeKind land, int tone)
    {
        if (land == BiomeKind.GlowcapForest)
        {
            return tone < 0 ? s_mossDark : s_mossPale;
        }

        if (land == BiomeKind.SunlessShore)
        {
            return tone < 0 ? s_wetDark : s_sandPale;
        }

        if (land == BiomeKind.CrystalForest)
        {
            return tone < 0 ? s_glassDark : s_glassPale;
        }

        return tone < 0 ? s_soot : s_ashPale;
    }

    // Two of the three tones: where the field is low the dark one, where it is high the pale one, the ground's own between.
    private static void Patches(in TileCanvas canvas, DeepGround lands)
    {
        const int Across = (int)(TileCanvas.Side / Patch);
        for (int row = 0; row < Across; row++)
        {
            int from = 0;
            ColorRgba run = default;
            float y = canvas.Top + ((row + 0.5f) * Patch);
            for (int column = 0; column <= Across; column++)
            {
                ColorRgba here = default;
                if (column < Across)
                {
                    float x = canvas.Left + ((column + 0.5f) * Patch);
                    int tone = ToneAt(x, y);
                    here = tone == 0 ? default : ToneOf(lands.Under(x, y), tone);
                }

                if (column > 0 && here.Equals(run) && column < Across)
                {
                    continue;
                }

                if (run.A != 0)
                {
                    canvas.Local(from * Patch, row * Patch, (column - from) * Patch, Patch, run);
                }

                from = column;
                run = here;
            }
        }
    }

    private static int ToneAt(float x, float y)
    {
        // The edges of a tone are shaken, so that none runs straight along the patches it is laid in.
        int pixelX = (int)MathF.Floor(x / ArtPixels.Size);
        int pixelY = (int)MathF.Floor(y / ArtPixels.Size);
        x += (Shake * ShoreLine.Noise(pixelX, pixelY, 16, 0xDEE5u)) + (Shake * 0.5f * ShoreLine.Noise(pixelX, pixelY, 6, 0xDEE6u));
        y += (Shake * ShoreLine.Noise(pixelX, pixelY, 16, 0xDEE7u)) + (Shake * 0.5f * ShoreLine.Noise(pixelX, pixelY, 6, 0xDEE8u));
        float noise = (Value(x / Field, y / Field) * 0.75f) + (Value(x / (Field * 0.3f), y / (Field * 0.3f)) * 0.25f);
        return noise < 0.38f ? -1 : noise > 0.62f ? 1 : 0;
    }

    private static float Value(float x, float y)
    {
        int x0 = (int)MathF.Floor(x);
        int y0 = (int)MathF.Floor(y);
        float tx = x - x0;
        float ty = y - y0;
        float top = float.Lerp(CellHash.Unit(x0, y0, ToneSalt), CellHash.Unit(x0 + 1, y0, ToneSalt), tx);
        float bottom = float.Lerp(CellHash.Unit(x0, y0 + 1, ToneSalt), CellHash.Unit(x0 + 1, y0 + 1, ToneSalt), tx);
        return float.Lerp(top, bottom, ty);
    }

    // A cushion of moss with a lit top, and a speck or two that glow in it.
    private static void Moss(in TileCanvas canvas)
    {
        uint draw = CellHash.Of(canvas.TileX, canvas.TileY, MarkSalt);
        if (draw % 100u >= 26u)
        {
            return;
        }

        float x = 3f + ((draw >> 8) % 6u * 3f);
        float y = 6f + ((draw >> 12) % 5u * 3f);
        canvas.Local(x, y, 10.5f, 4.5f, s_moss);
        canvas.Local(x + 1.5f, y - 1.5f, 6f, 1.5f, s_moss);
        canvas.Local(x + 3f, y + 4.5f, 9f, 1.5f, s_moss);
        canvas.Local(x + 1.5f, y, 4.5f, 1.5f, s_mossLit);
        if ((draw >> 16) % 3u != 0u)
        {
            canvas.Local(x + 4.5f, y + 1.5f, 1.5f, 1.5f, s_speck);
        }

        if ((draw >> 20) % 4u == 0u)
        {
            canvas.Local(x + 12f, y + 6f, 1.5f, 1.5f, s_speck);
        }
    }

    // Lines the water left, running on from tile to tile and breaking off now and then.
    private static void Ripples(in TileCanvas canvas, DeepGround lands)
    {
        const float Apart = 18f;
        int first = (int)MathF.Floor(canvas.Top / Apart) - 1;
        int last = (int)MathF.Ceiling((canvas.Top + TileCanvas.Side) / Apart);
        for (int line = first; line <= last; line++)
        {
            // A piece is half a tile or a whole one long, and steps up or down from the one before.
            for (int half = 0; half < 2; half++)
            {
                float x = canvas.Left + (half * TileCanvas.Side * 0.5f);
                int piece = (int)MathF.Floor(x / 48f);
                float y = (line * Apart) + (MathF.Round(MathF.Sin((x * 0.045f) + (line * 1.9f)) * 2f) * 1.5f);
                if (CellHash.Of(piece, line, MarkSalt + 1u) % 3u == 0u ||
                    lands.Under(x + (TileCanvas.Side * 0.25f), y) != BiomeKind.SunlessShore)
                {
                    continue;
                }

                canvas.Fill(x, y, x + (TileCanvas.Side * 0.5f), y + 1.5f, s_ripple);
                canvas.Fill(x, y + 1.5f, x + (TileCanvas.Side * 0.5f), y + 3f, s_rippleShade);
            }
        }

    }

    private static void Shell(in TileCanvas canvas)
    {
        uint draw = CellHash.Of(canvas.TileX, canvas.TileY, MarkSalt + 2u);
        if (draw % 100u < 7u)
        {
            float x = 6f + ((draw >> 8) % 6u * 3f);
            float y = 6f + ((draw >> 12) % 6u * 3f);
            canvas.Local(x, y, 4.5f, 1.5f, s_shell);
            canvas.Local(x + 1.5f, y - 1.5f, 1.5f, 1.5f, s_shell);
            canvas.Local(x + 1.5f, y + 1.5f, 4.5f, 1.5f, s_rippleShade);
        }
    }

    // Slivers of crystal lying in the floor, and the thin veins between them.
    private static void Facets(in TileCanvas canvas)
    {
        uint draw = CellHash.Of(canvas.TileX, canvas.TileY, MarkSalt);
        if (draw % 100u < 24u)
        {
            float x = 6f + ((draw >> 8) % 6u * 3f);
            float y = 9f + ((draw >> 12) % 5u * 3f);
            for (int i = 0; i < 4; i++)
            {
                canvas.Local(x + (i * 1.5f), y - (i * 1.5f), 3f, 3f, s_facet);
            }

            canvas.Local(x + 4.5f, y - 4.5f, 1.5f, 1.5f, s_facetLit);
            canvas.Local(x - 3f, y + 1.5f, 1.5f, 1.5f, s_facet);
        }
        else if (draw % 100u < 40u)
        {
            float x = (draw >> 8) % 8u * 3f;
            float y = (draw >> 12) % 8u * 3f;
            canvas.Local(x, y, 7.5f, 1.5f, s_vein);
            canvas.Local(x + 7.5f, y + 1.5f, 6f, 1.5f, s_vein);
            canvas.Local(x + 13.5f, y, 4.5f, 1.5f, s_vein);
        }
    }

    // Cooled basalt breaks into columns: their joints cross tiles, drawn from a lattice wider than a tile.
    private static void Joints(in TileCanvas canvas, DeepGround lands)
    {
        const float Wide = 42f;
        const float Deep = 36f;
        int firstRow = (int)MathF.Floor(canvas.Top / Deep);
        int lastRow = (int)MathF.Floor((canvas.Top + TileCanvas.Side) / Deep);
        for (int row = firstRow; row <= lastRow; row++)
        {
            float offset = (row & 1) * (Wide * 0.5f);
            int firstColumn = (int)MathF.Floor((canvas.Left - offset) / Wide);
            int lastColumn = (int)MathF.Floor((canvas.Left + TileCanvas.Side - offset) / Wide);
            for (int column = firstColumn; column <= lastColumn; column++)
            {
                uint draw = CellHash.Of(column, row, MarkSalt + 3u);
                if (draw % 3u == 0u ||
                    lands.Under((column * Wide) + offset + (Wide * 0.5f), (row * Deep) + (Deep * 0.5f)) != BiomeKind.SeaOfFire)
                {
                    continue;
                }

                float x = (column * Wide) + offset + ((draw >> 4) % 4u * 1.5f);
                float y = (row * Deep) + ((draw >> 8) % 4u * 1.5f);
                canvas.Fill(x + 6f, y, x + Wide - 6f, y + 1.5f, s_joint);
                canvas.Fill(x + 6f, y + 1.5f, x + Wide - 6f, y + 3f, s_jointLit);
                canvas.Fill(x, y + 4.5f, x + 1.5f, y + Deep - 6f, s_joint);
                canvas.Fill(x + 1.5f, y + 1.5f, x + 6f, y + 4.5f, s_joint);
                canvas.Fill(x + 1.5f, y + Deep - 6f, x + 6f, y + Deep - 3f, s_joint);
            }
        }
    }
}
