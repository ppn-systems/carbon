// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Flight;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Landmarks.Balloons;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>
/// Draws the camps of the balloons moored out in the country, on the ground under everything that stands, with the light
/// of their lanterns. The town's dock and the balloon by the spawn have none.
/// </summary>
internal sealed class BalloonCampRenderer
{
    // How far outside the view a camp may still reach in, in world units.
    private const float CullMargin = 160f;

    private static readonly ColorRgba s_lantern = new(255, 176, 92, 255);

    private GeometryCellCanvas? _canvas;
    private GeometryBatch? _batch;

    public void Draw(
        GeometryBatch batch, ReadOnlySpan<(int Tx, int Ty)> balloons, List<PointLight> lights, ChunkWorld2D world, in ViewBounds view,
        float time, float night, bool still)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(lights);
        ArgumentNullException.ThrowIfNull(world);
        if (world.Generator is not IWildBalloonSites { Balloons: { } wild })
        {
            return;
        }

        float tile = world.TileSize;
        for (int i = 0; i < balloons.Length; i++)
        {
            (int tx, int ty) = balloons[i];
            Vector2 anchor = new((tx + 0.5f) * tile, (ty + 0.5f) * tile);
            if (anchor.X >= view.MinX - CullMargin && anchor.X <= view.MaxX + CullMargin &&
                anchor.Y >= view.MinY - CullMargin && anchor.Y <= view.MaxY + CullMargin && IsWild(wild, tx, ty))
            {
                this.DrawCamp(batch, lights, anchor, time, night, still);
            }
        }
    }

    private static bool IsWild(WildBalloonResolver wild, int tileX, int tileY)
    {
        (int cellX, int cellY) = WildBalloonResolver.CellOfTile(tileX, tileY);
        if (!WildBalloonResolver.CouldStandNear(cellX, cellY, tileX, tileY, tileX, tileY, reach: 0))
        {
            return false;
        }

        return wild.TryPeekCell(cellX, cellY, out WildBalloonSite site) && site.Exists && site.TileX == tileX && site.TileY == tileY;
    }

    private void DrawCamp(GeometryBatch batch, List<PointLight> lights, Vector2 anchor, float time, float night, bool still)
    {
        if (!ReferenceEquals(_batch, batch))
        {
            _batch = batch;
            _canvas = new GeometryCellCanvas(batch);
        }

        float art = WildPixels.Of(batch);
        float cell = AirshipBalloonRenderer.CellFor(art);
        Vector2 ground = WildPixels.Snap(anchor + new Vector2(0f, 9f), art);
        GeometryCellCanvas canvas = _canvas!;
        canvas.CellSize = cell;
        canvas.Origin = ground;
        bool lit = LampRule.Lit(night);
        BalloonCampPainter.Paint(canvas, still ? 0f : 0.1f + (time * 4f), lit);
        if (lit)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 glass = ground + (new Vector2(side * (BalloonCampPainter.LanternColumn - 6), BalloonCampPainter.LanternFoot - BalloonCampPainter.LanternRise) * cell);
                lights.Add(new PointLight(glass, 95f, s_lantern, 0.3f + (0.3f * night)));
            }
        }
    }
}
