// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Minimap.Land;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>
/// The clouds on the plate of unexplored ground: clusters of 4 pixel cells, 24 to 56 pixels wide with bare plate between,
/// lit on top and left. They hold to places of the world and drift slowly. Explored land is drawn over them.
/// </summary>
internal static class FogClouds
{
    internal const float Cell = 4f;
    internal const float DriftPerSecond = 2f;

    // A lattice step is a power of two of tiles that is this many pixels or more, and less than twice as many.
    private const float MinSpacing = 48f;
    private const int ChanceSalt = 41;
    private const int PuffSalt = 43;

    /// <summary>
    /// Draws the clouds over <paramref name="clip"/>; <paramref name="seconds"/> moves them. A cluster that the land of
    /// <paramref name="covered"/> hides entirely is left out.
    /// </summary>
    public static void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, in WorldMapView view, in RectangleF clip, double seconds, ExploredChunks? covered = null)
    {
        float step = StepTiles(view.PixelsPerTile);
        float spacing = step * view.PixelsPerTile;
        float drift = (float)(seconds * DriftPerSecond);
        Vector2 origin = view.Project(0f, 0f) + new Vector2(drift, 0f);
        float reach = CloudShapes.Columns * Cell;
        int firstX = (int)MathF.Floor((clip.X - reach - origin.X) / spacing);
        int lastX = (int)MathF.Ceiling((clip.Right + reach - origin.X) / spacing);
        int firstY = (int)MathF.Floor((clip.Y - reach - origin.Y) / spacing);
        int lastY = (int)MathF.Ceiling((clip.Bottom + reach - origin.Y) / spacing);
        int level = (int)MathF.Round(MathF.Log2(step));
        for (int j = firstY; j <= lastY; j++)
        {
            for (int i = firstX; i <= lastX; i++)
            {
                uint chance = TileHash.At(i, j, ChanceSalt + level);
                if (chance % 100 >= 68)
                {
                    continue;
                }

                // A cluster sits off the lattice point, so no rows of clouds appear.
                float jitterX = Unit(chance >> 8) - 0.5f;
                float jitterY = Unit(chance >> 16) - 0.5f;
                float x = origin.X + ((i + (jitterX * 0.9f)) * spacing);
                float y = origin.Y + ((j + (jitterY * 0.9f)) * spacing);
                Vector2 centre = new(MathF.Round(x), MathF.Round(y));
                if (covered is not null && IsHidden(covered, in view, centre))
                {
                    continue;
                }

                DrawCluster(spriteBatch, skin, CloudShapes.Pick(TileHash.At(i, j, PuffSalt + level)), centre, in clip);
            }
        }
    }

    // Only land with every neighbour explored has no fog eaten into it, so nothing shows through it.
    private static bool IsHidden(ExploredChunks covered, in WorldMapView view, Vector2 centre)
    {
        Vector2 half = new(CloudShapes.Columns * Cell * 0.5f, CloudShapes.Rows * Cell * 0.5f);
        Vector2 origin = view.Project(0f, 0f);
        Vector2 min = (centre - half - origin) / view.PixelsPerTile;
        Vector2 max = (centre + half - origin) / view.PixelsPerTile;
        int lastX = Chunk2D.ToChunkCoord((int)MathF.Floor(max.X));
        int lastY = Chunk2D.ToChunkCoord((int)MathF.Floor(max.Y));
        for (int cy = Chunk2D.ToChunkCoord((int)MathF.Floor(min.Y)); cy <= lastY; cy++)
        {
            for (int cx = Chunk2D.ToChunkCoord((int)MathF.Floor(min.X)); cx <= lastX; cx++)
            {
                if (!covered.IsExplored(cx, cy) || covered.ExploredAround(cx, cy) != ExploredNeighbours.All)
                {
                    return false;
                }
            }
        }

        return true;
    }

    // A number from 0 to 0.99 out of a hash.
    private static float Unit(uint hash) => hash % 100 / 100f;

    private static float StepTiles(float pixelsPerTile)
    {
        float tiles = 1f;
        while (tiles * pixelsPerTile < MinSpacing && tiles < 4096f)
        {
            tiles *= 2f;
        }

        return tiles;
    }

    private static void DrawCluster(SpriteBatch spriteBatch, NineSliceUiSkin skin, ReadOnlySpan<CloudRun> runs, Vector2 centre, in RectangleF clip)
    {
        Vector2 corner = centre - new Vector2(CloudShapes.Columns * Cell * 0.5f, CloudShapes.Rows * Cell * 0.5f);
        for (int i = 0; i < runs.Length; i++)
        {
            CloudRun run = runs[i];
            RectangleF rect = new(corner.X + (run.Column * Cell), corner.Y + (run.Row * Cell), run.Length * Cell, Cell);
            Fill(spriteBatch, skin, rect, in clip, run.Lit ? MapColors.CloudLit : MapColors.Cloud);
        }
    }

    private static void Fill(SpriteBatch spriteBatch, NineSliceUiSkin skin, RectangleF rect, in RectangleF clip, ColorRgba color)
    {
        float x0 = MathF.Max(rect.X, clip.X);
        float y0 = MathF.Max(rect.Y, clip.Y);
        float x1 = MathF.Min(rect.Right, clip.Right);
        float y1 = MathF.Min(rect.Bottom, clip.Bottom);
        if (x1 > x0 && y1 > y0)
        {
            skin.DrawFill(spriteBatch, new RectangleF(x0, y0, x1 - x0, y1 - y0), color);
        }
    }
}
