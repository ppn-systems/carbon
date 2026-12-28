// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;

namespace Carbon.Desktop.Hud.Minimap;

/// <summary>
/// Paints a land survey as the game's map paints the land: the biomes' map colours, a coast line, and slopes lit from the
/// north-west. The sea darkens with its distance from the coast.
/// </summary>
internal static class LandSurveyPainter
{
    private const float DeepSea = 160f;
    private const float SlopeLight = 1.7f;

    /// <summary>Returns the survey as rows of RGBA pixels, one pixel a cell, north first.</summary>
    public static byte[] Paint(LandSurvey survey, IVectorArtLibrary? art)
    {
        ArgumentNullException.ThrowIfNull(survey);
        ColorRgba shallow = MinimapPalette.GetBiomeColor(BiomeKind.ShallowWater, art);
        ColorRgba deep = MinimapPalette.GetBiomeColor(BiomeKind.DeepOcean, art);
        int side = survey.Side;
        byte[] pixels = new byte[side * side * 4];
        for (int row = 0; row < side; row++)
        {
            for (int column = 0; column < side; column++)
            {
                ref readonly MapTile tile = ref survey.TileAt(column, row);
                ColorRgba color = IsSea(in tile)
                    ? Sea(survey, column, row, shallow, deep)
                    : Land(survey, column, row, art);
                int at = ((row * side) + column) * 4;
                pixels[at] = color.R;
                pixels[at + 1] = color.G;
                pixels[at + 2] = color.B;
                pixels[at + 3] = 255;
            }
        }

        return pixels;
    }

    private static bool IsSea(in MapTile tile) => tile.Biome is BiomeKind.DeepOcean or BiomeKind.ShallowWater;

    private static ColorRgba Sea(LandSurvey survey, int column, int row, ColorRgba shallow, ColorRgba deep)
    {
        float distance = survey.CoastDistanceAt(column, row);
        float depth = MathF.Sqrt(Math.Clamp((distance - survey.TilesPerCell) / DeepSea, 0f, 1f));
        ColorRgba color = new(Mix(shallow.R, deep.R, depth), Mix(shallow.G, deep.G, depth), Mix(shallow.B, deep.B, depth), 255);

        // Surf along the coast.
        return distance <= survey.TilesPerCell * 1.5f ? MinimapPalette.Scale(color, 1.2f) : color;
    }

    private static ColorRgba Land(LandSurvey survey, int column, int row, IVectorArtLibrary? art)
    {
        ref readonly MapTile tile = ref survey.TileAt(column, row);
        float slope = Height(survey, column - 1, row - 1) - Height(survey, column + 1, row + 1);
        float light = 1f + Math.Clamp(-slope * SlopeLight, -0.16f, 0.16f);
        ColorRgba color = MinimapPalette.Scale(MinimapPalette.GetTileColor(in tile, art), light);
        bool shore = TouchesSea(survey, column - 1, row) || TouchesSea(survey, column + 1, row)
            || TouchesSea(survey, column, row - 1) || TouchesSea(survey, column, row + 1);
        return shore ? MinimapPalette.Scale(color, MinimapPalette.ShoreShade) : color;
    }

    private static float Height(LandSurvey survey, int column, int row) =>
        survey.TileAt(Math.Clamp(column, 0, survey.Side - 1), Math.Clamp(row, 0, survey.Side - 1)).Elevation;

    private static bool TouchesSea(LandSurvey survey, int column, int row) =>
        (uint)column < (uint)survey.Side && (uint)row < (uint)survey.Side && IsSea(in survey.TileAt(column, row));

    private static byte Mix(byte from, byte to, float amount) => (byte)(from + ((to - from) * amount));
}
