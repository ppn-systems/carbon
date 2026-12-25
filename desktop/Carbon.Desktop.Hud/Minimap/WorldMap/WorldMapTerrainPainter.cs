// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>The land of the map: the explored chunks, the mist where exploring ends and, zoomed in, the chunk grid.</summary>
internal sealed class WorldMapTerrainPainter : IDisposable
{
    private static readonly ColorRgba s_fog = new(10, 14, 22, 255);
    private static readonly ColorRgba s_grid = new(38, 48, 66, 95);

    // The chunk grid shows only when zoomed in enough to be a useful scale reference.
    private const float GridMinPixelsPerTile = 2.5f;

    // Fog feathering: bands per explored edge, each a fraction of a chunk wide, fading from this alpha.
    private const int FogBandSteps = 4;
    private const float FogBandFraction = 0.06f;
    private const int FogBandAlpha = 150;

    private readonly WorldMapAtlasCache _atlas;

    public WorldMapTerrainPainter(IGraphicsDevice device) => _atlas = new WorldMapAtlasCache(device);

    /// <summary>Brings the atlas up to date; call it before a batch is open.</summary>
    public void Prepare(ExploredMapArchive archive, ChunkWorld2D world, in WorldMapView view) => _atlas.PrepareAtlas(archive, world, in view);

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, ChunkWorld2D world, in WorldMapLayout layout, in WorldMapView view)
    {
        skin.DrawFill(spriteBatch, in layout.MapViewport, s_fog);
        _atlas.DrawExploredTerrain(spriteBatch, world, in view);
    }

    public static void DrawGeometry(GeometryBatch batch, ExploredMapArchive archive, in WorldMapLayout layout, in WorldMapView view)
    {
        DrawFogEdges(batch, archive, in view, in layout);
        if (view.PixelsPerTile < GridMinPixelsPerTile)
        {
            return;
        }

        (int minCx, int minCy, int maxCx, int maxCy) = view.VisibleChunks();
        for (int cx = minCx; cx <= maxCx + 1; cx++)
        {
            float x = view.Project(cx * Chunk2D.Size, 0f).X;
            if (x >= layout.MapViewport.X && x <= layout.MapViewport.Right)
            {
                batch.DrawLine(new Vector2(x, layout.MapViewport.Y), new Vector2(x, layout.MapStatusStrip.Y), s_grid, 1f);
            }
        }

        for (int cy = minCy; cy <= maxCy + 1; cy++)
        {
            float y = view.Project(0f, cy * Chunk2D.Size).Y;
            if (y >= layout.MapViewport.Y && y <= layout.MapStatusStrip.Y)
            {
                batch.DrawLine(new Vector2(layout.MapViewport.X, y), new Vector2(layout.MapViewport.Right, y), s_grid, 1f);
            }
        }
    }

    public void Dispose() => _atlas.Dispose();

    // Each side of an explored chunk that borders an unexplored one gets a soft band of fog colour fading inward, so
    // exploration reads as a misty frontier instead of a hard square grid.
    private static void DrawFogEdges(GeometryBatch batch, ExploredMapArchive archive, in WorldMapView view, in WorldMapLayout layout)
    {
        (int minCx, int minCy, int maxCx, int maxCy) = view.VisibleChunks();
        float chunkPx = Chunk2D.Size * view.PixelsPerTile;
        float band = MathF.Max(1f, chunkPx * FogBandFraction);
        RectangleF clip = new(layout.MapViewport.X, layout.MapViewport.Y, layout.MapViewport.Width, layout.MapStatusStrip.Y - layout.MapViewport.Y);
        for (int cy = minCy; cy <= maxCy; cy++)
        {
            for (int cx = minCx; cx <= maxCx; cx++)
            {
                if (!archive.TryGetChunkSnapshot(cx, cy, out _))
                {
                    continue;
                }

                Vector2 origin = view.Project(cx * Chunk2D.Size, cy * Chunk2D.Size);
                bool north = !archive.TryGetChunkSnapshot(cx, cy - 1, out _);
                bool south = !archive.TryGetChunkSnapshot(cx, cy + 1, out _);
                bool west = !archive.TryGetChunkSnapshot(cx - 1, cy, out _);
                bool east = !archive.TryGetChunkSnapshot(cx + 1, cy, out _);
                for (int step = 0; step < FogBandSteps; step++)
                {
                    float inset = step * band;
                    ColorRgba fog = s_fog with { A = (byte)(FogBandAlpha * (FogBandSteps - step) / FogBandSteps) };
                    if (north)
                    {
                        FillClipped(batch, new RectangleF(origin.X, origin.Y + inset, chunkPx, band), in clip, fog);
                    }

                    if (south)
                    {
                        FillClipped(batch, new RectangleF(origin.X, origin.Y + chunkPx - inset - band, chunkPx, band), in clip, fog);
                    }

                    if (west)
                    {
                        FillClipped(batch, new RectangleF(origin.X + inset, origin.Y, band, chunkPx), in clip, fog);
                    }

                    if (east)
                    {
                        FillClipped(batch, new RectangleF(origin.X + chunkPx - inset - band, origin.Y, band, chunkPx), in clip, fog);
                    }
                }
            }
        }
    }

    private static void FillClipped(GeometryBatch batch, RectangleF rect, in RectangleF clip, ColorRgba color)
    {
        float x0 = MathF.Max(rect.X, clip.X);
        float y0 = MathF.Max(rect.Y, clip.Y);
        float x1 = MathF.Min(rect.Right, clip.Right);
        float y1 = MathF.Min(rect.Bottom, clip.Bottom);
        if (x1 > x0 && y1 > y0)
        {
            batch.FillRectangle(new RectangleF(x0, y0, x1 - x0, y1 - y0), color);
        }
    }
}
