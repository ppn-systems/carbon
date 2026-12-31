// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Sky.Clouds;
using Carbon.Desktop.Rendering.World.Sky.Motes;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Sky.Islands;

/// <summary>Draws what hangs from the islands a view shows: their rock, what grows and floats there and their falls.</summary>
internal sealed class IslandSky(SkyAtlas atlas)
{
    // The rock and the falls hang this many tiles below their rim; spray reaches this far to the side of its fall.
    private const int HangTiles = 7;
    private const int SideTiles = 3;

    private readonly IslandShapes _shapes = new(atlas);
    private readonly RockPainter _rock = new();
    private readonly FallPainter _falls = new();
    private readonly ZoomedCells _cells = new();

    /// <summary>Paints the islands on <paramref name="canvas"/>, whose cells are the view's art pixels.</summary>
    public void Paint(ICellCanvas canvas, ChunkWorld2D world, in SkyView view, in CloudTones cloud)
    {
        _cells.Begin(canvas, view.Unit / view.Cell);
        SkyView own = view with { Cell = view.Unit };
        float chunk = Chunk2D.Size * view.TileSize;

        // A fall is kept by the chunk of its westmost tile, so the view looks a whole fall further west.
        int firstX = (int)MathF.Floor((view.Bounds.X - ((FallBaker.Widest + SideTiles) * view.TileSize)) / chunk);
        int lastX = (int)MathF.Floor((view.Bounds.X + view.Bounds.Width + (SideTiles * view.TileSize)) / chunk);
        int firstY = (int)MathF.Floor((view.Bounds.Y - (HangTiles * view.TileSize)) / chunk);
        int lastY = (int)MathF.Floor((view.Bounds.Y + view.Bounds.Height + view.TileSize) / chunk);
        _rock.Tint(view.Hour, view.Night);
        for (int cy = firstY; cy <= lastY; cy++)
        {
            for (int cx = firstX; cx <= lastX; cx++)
            {
                ChunkSky sky = _shapes.At(world, cx, cy, view.TileSize, view.Unit);
                _rock.Paint(_cells, in own, sky);
                HangingPainter.Paint(_cells, in own, sky, _rock.Colors);
            }
        }

        // Every fall lies over all the rock, so no chunk's rock cuts its neighbour's water.
        for (int cy = firstY; cy <= lastY; cy++)
        {
            for (int cx = firstX; cx <= lastX; cx++)
            {
                _falls.Paint(_cells, in own, _shapes.At(world, cx, cy, view.TileSize, view.Unit), in cloud);
            }
        }
    }
}
