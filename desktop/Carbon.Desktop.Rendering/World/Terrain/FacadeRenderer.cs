// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using static Carbon.Desktop.Rendering.World.Terrain.RoofRenderer;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>Draws what faces the camera on a roofed room: its entrances and shop sign.</summary>
internal sealed class FacadeRenderer
{
    private readonly float _tileSize;
    private readonly Vector2[] _poly = new Vector2[8];

    /// <summary>Initializes a new instance of the <see cref="FacadeRenderer"/> class.</summary>
    /// <param name="tileSize">Tile edge in world pixels.</param>
    public FacadeRenderer(float tileSize) => _tileSize = tileSize;

    /// <summary>Draws the entrances hidden under the roof and the shop sign.</summary>
    public void DrawFront(GeometryBatch batch, in RoofRoom room, float x0, float y0, float x1, float y1, float alpha)
    {
        RoofPalette p = RoofPalette.For(room.Style).Faded(alpha);
        const float Lift = 7f;
        const float Eave = 3f;
        float left = x0 - Eave;
        float right = x1 + Eave;
        float top = y0 - Lift - Eave;
        float bottom = y1 - (_tileSize * 0.55f);
        float w = right - left;
        _ = top;

        // Entrances on the side or back walls are hidden under the roof: mark them with a small awning and door.
        if (room.DoorX != int.MinValue && room.DoorY != room.MaxY)
        {
            this.DrawSideEntrance(batch, in room, p, alpha);
        }

        if (room.Emblem != RoofEmblem.None)
        {
            float sx = left + (w * 0.5f);
            float sy = bottom - 2f;
            this.DrawSign(batch, room.Emblem, sx, sy, alpha);
        }
    }

    private void DrawSideEntrance(GeometryBatch batch, in RoofRoom room, in RoofPalette p, float alpha)
    {
        float tx = room.DoorX * _tileSize;
        float ty = room.DoorY * _tileSize;
        float s = _tileSize;
        ColorRgba door = new ColorRgba(120, 72, 36, 255).WithAlphaFactor(alpha);
        ColorRgba frame = new ColorRgba(64, 38, 20, 255).WithAlphaFactor(alpha);
        if (room.DoorX == room.MinX || room.DoorX == room.MaxX)
        {
            // West or east wall: the door leaf seen edge-on under a little lean-to roof.
            bool west = room.DoorX == room.MinX;
            float ox = west ? tx - 7f : tx + s - 5f;
            batch.FillRectangle(new RectangleF(ox - 1f, ty + 3f, 14f, s - 2f), frame);
            batch.FillRectangle(new RectangleF(ox + 1f, ty + 5f, 10f, s - 6f), door);
            batch.FillRectangle(new RectangleF(west ? ox - 4f : ox - 2f, ty - 3f, 18f, 7f), p.Dark);
            batch.DrawRectangle(new RectangleF(west ? ox - 4f : ox - 2f, ty - 3f, 18f, 7f), p.Outline, 1f);
        }
        else
        {
            // North wall: a gabled porch roof poking out over the door.
            _poly[0] = new Vector2(tx - 4f, ty + 2f);
            _poly[1] = new Vector2(tx + s + 4f, ty + 2f);
            _poly[2] = new Vector2(tx + (s * 0.5f), ty - 12f);
            batch.FillConvexPolygon(_poly.AsSpan(0, 3), p.Light);
            batch.FillRectangle(new RectangleF(tx + 6f, ty - 2f, s - 12f, 6f), door);
        }
    }

    private void DrawSign(GeometryBatch batch, RoofEmblem emblem, float cx, float cy, float alpha)
    {
        RectangleF board = new(cx - 11f, cy - 2f, 22f, 14f);
        batch.FillRectangle(new RectangleF(board.X - 1f, board.Y - 1f, board.Width + 2f, board.Height + 2f), new ColorRgba(41, 28, 18, 255).WithAlphaFactor(alpha));
        batch.FillRectangle(board, new ColorRgba(146, 98, 52, 255).WithAlphaFactor(alpha));
        if (emblem == RoofEmblem.Anvil)
        {
            _poly[0] = new Vector2(cx - 7f, cy + 2f);
            _poly[1] = new Vector2(cx + 8f, cy + 2f);
            _poly[2] = new Vector2(cx + 4f, cy + 5f);
            _poly[3] = new Vector2(cx - 3f, cy + 5f);
            batch.FillConvexPolygon(_poly.AsSpan(0, 4), new ColorRgba(55, 60, 68, 255).WithAlphaFactor(alpha));
            batch.FillRectangle(new RectangleF(cx - 2f, cy + 5f, 4f, 3f), new ColorRgba(55, 60, 68, 255).WithAlphaFactor(alpha));
            batch.FillRectangle(new RectangleF(cx - 5f, cy + 8f, 10f, 2f), new ColorRgba(55, 60, 68, 255).WithAlphaFactor(alpha));
        }
        else
        {
            batch.FillCircle(new Vector2(cx, cy + 5f), 4.5f, new ColorRgba(180, 120, 20, 255).WithAlphaFactor(alpha), 14);
            batch.FillCircle(new Vector2(cx, cy + 5f), 3.2f, new ColorRgba(251, 191, 36, 255).WithAlphaFactor(alpha), 14);
            batch.FillRectangle(new RectangleF(cx - 0.6f, cy + 2.8f, 1.2f, 4.4f), new ColorRgba(180, 120, 20, 255).WithAlphaFactor(alpha));
        }
    }
}
