// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Rendering.World.Terrain;

internal sealed partial class RoofRenderer
{
    /// <summary>Draws every visible roof, cut away over the player's building and faded near it (<see cref="RoofAlphaAt"/>).</summary>
    public void Draw(GeometryBatch batch, BuildingGrid grid, Vector2 playerWorld, float minX, float minY, float maxX, float maxY, float time)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(grid);
        int playerBuilding = this.PlayerBuilding(grid, playerWorld);
        if (playerBuilding >= 0)
        {
            _lastActiveBuilding = playerBuilding;
        }
        for (int i = 0; i < _rooms.Count; i++)
        {
            RoofRoom room = _rooms[i];
            float rx0 = room.MinX * _tileSize;
            float ry0 = room.MinY * _tileSize;
            float rx1 = (room.MaxX + 1) * _tileSize;
            float ry1 = (room.MaxY + 1) * _tileSize;
            if (rx1 < minX || rx0 > maxX || ry1 < minY - _tileSize || ry0 > maxY)
            {
                continue;
            }

            float alpha = this.BuildingAlpha(_buildingOf[i], playerWorld, playerBuilding);
            if (alpha <= 0.01f)
            {
                continue;
            }

            if (room.IsRectangular)
            {
                this.DrawRectRoof(batch, in room, rx0, ry0, rx1, ry1, time, alpha);
            }
            else
            {
                this.DrawTileRoof(batch, grid, in room, alpha);
            }
        }
    }

    /// <summary>Darkens everything outside the active building when the player is indoors (smoothly blended with <paramref name="interiorBlend"/>).</summary>
    public void DrawExteriorMask(GeometryBatch batch, BuildingGrid grid, Vector2 playerWorld, float interiorBlend, float minX, float minY, float maxX, float maxY)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(grid);

        int building = this.ActiveOrFadingBuilding(grid, playerWorld, interiorBlend);
        if (building < 0 || interiorBlend <= 0.005f)
        {
            return;
        }

        float t = Math.Clamp(interiorBlend, 0f, 1f);
        float smooth = t * t * (3f - (2f * t));
        byte alpha = (byte)MathF.Round(255f * smooth);
        if (alpha == 0)
        {
            return;
        }

        ColorRgba maskColor = new(3, 4, 8, alpha);
        (int bMinX, int bMinY, int bMaxX, int bMaxY) = _buildings[building];
        float bx0 = bMinX * _tileSize;
        float by0 = bMinY * _tileSize;
        float bx1 = (bMaxX + 1) * _tileSize;
        float by1 = (bMaxY + 1) * _tileSize;

        float mMinX = MathF.Min(minX - 64f, bx0);
        float mMaxX = MathF.Max(maxX + 64f, bx1);
        float mMinY = MathF.Min(minY - 64f, by0);
        float mMaxY = MathF.Max(maxY + 64f, by1);

        if (by0 > mMinY)
        {
            batch.FillRectangle(new RectangleF(mMinX, mMinY, mMaxX - mMinX, by0 - mMinY), maskColor);
        }

        if (mMaxY > by1)
        {
            batch.FillRectangle(new RectangleF(mMinX, by1, mMaxX - mMinX, mMaxY - by1), maskColor);
        }

        if (bx0 > mMinX)
        {
            batch.FillRectangle(new RectangleF(mMinX, by0, bx0 - mMinX, by1 - by0), maskColor);
        }

        if (mMaxX > bx1)
        {
            batch.FillRectangle(new RectangleF(bx1, by0, mMaxX - bx1, by1 - by0), maskColor);
        }

        if (!_buildingIsSingleRect[building])
        {
            for (int ty = bMinY; ty <= bMaxY; ty++)
            {
                for (int tx = bMinX; tx <= bMaxX; tx++)
                {
                    if (!this.IsTileInBuilding(grid, tx, ty, building))
                    {
                        batch.FillRectangle(new RectangleF(tx * _tileSize, ty * _tileSize, _tileSize, _tileSize), maskColor);
                    }
                }
            }
        }
    }

    private void DrawRectRoof(GeometryBatch batch, in RoofRoom room, float x0, float y0, float x1, float y1, float time, float alpha)
    {
        RoofPalette p = RoofPalette.For(room.Style).Faded(alpha);
        const float Lift = 7f;   // the roof floats above the wall tops (2.5D)
        const float Eave = 3f;   // overhang past the walls

        // The roof stops on the top of the south wall row, so the front facade (and a south door) stays in view.
        float left = x0 - Eave;
        float right = x1 + Eave;
        float top = y0 - Lift - Eave;
        float bottom = y1 - (_tileSize * 0.55f);
        float w = right - left;
        float h = bottom - top;

        // Shadow cast on the ground south of the house, then the front fascia that sells the height.
        batch.FillRectangle(new RectangleF(x0, bottom, x1 - x0, 5f), new ColorRgba(0, 0, 0, 60).WithAlphaFactor(alpha));
        batch.FillRectangle(new RectangleF(left, bottom - 2f, w, 4f), p.Fascia);

        if (room.Style == RoofStyle.FlatClay)
        {
            batch.FillRectangle(new RectangleF(left, top, w, h), p.Dark);
            batch.FillRectangle(new RectangleF(left + 4f, top + 4f, w - 8f, h - 8f), p.Light);
            for (float vy = top + 10f; vy < bottom - 8f; vy += 14f)
            {
                batch.DrawLine(new Vector2(left + 6f, vy), new Vector2(right - 6f, vy), p.Line, 1f);
            }

            // Roof hatch and water spouts.
            batch.FillRectangle(new RectangleF(left + (w * 0.62f), top + (h * 0.35f), 9f, 7f), p.Dark);
            batch.FillRectangle(new RectangleF(left + 6f, bottom - 2f, 4f, 5f), p.Fascia);
            batch.FillRectangle(new RectangleF(right - 10f, bottom - 2f, 4f, 5f), p.Fascia);
        }
        else
        {
            // Gable roof: the ridge runs along the long side; the far slope is lit, the near one in shade.
            bool ridgeX = w >= h;
            if (ridgeX)
            {
                float mid = top + (h * 0.5f);
                batch.FillRectangle(new RectangleF(left, top, w, mid - top), p.Light);
                batch.FillRectangle(new RectangleF(left, mid, w, bottom - mid), p.Dark);
                for (float sy = top + 5f; sy < bottom - 2f; sy += 6f)
                {
                    batch.DrawLine(new Vector2(left + 1f, sy), new Vector2(right - 1f, sy), p.Line, 1f);
                }

                if (room.Style == RoofStyle.Thatch)
                {
                    for (float sx = left + 3f; sx < right; sx += 5f)
                    {
                        batch.DrawLine(new Vector2(sx, top + 1f), new Vector2(sx + 1.5f, bottom - 1f), p.Line, 1f);
                    }
                }

                batch.DrawLine(new Vector2(left, mid), new Vector2(right, mid), p.Ridge, 2.5f);
                if (room.Style == RoofStyle.SnowSlate)
                {
                    batch.FillRectangle(new RectangleF(left, top, w, (mid - top) * 0.8f), p.Snow);
                    for (float sx = left + 2f; sx < right - 4f; sx += 9f)
                    {
                        batch.FillRectangle(new RectangleF(sx, top + ((mid - top) * 0.8f) - 1f, 4f, 3f), p.Snow);
                    }
                }
            }
            else
            {
                float mid = left + (w * 0.5f);
                batch.FillRectangle(new RectangleF(left, top, mid - left, h), p.Light);
                batch.FillRectangle(new RectangleF(mid, top, right - mid, h), p.Dark);
                for (float sx = left + 5f; sx < right - 2f; sx += 6f)
                {
                    batch.DrawLine(new Vector2(sx, top + 1f), new Vector2(sx, bottom - 1f), p.Line, 1f);
                }

                batch.DrawLine(new Vector2(mid, top), new Vector2(mid, bottom), p.Ridge, 2.5f);
                if (room.Style == RoofStyle.SnowSlate)
                {
                    batch.FillRectangle(new RectangleF(left, top, w, h * 0.35f), p.Snow);
                }
            }
        }

        batch.DrawRectangle(new RectangleF(left, top, w, h), p.Outline, 1.5f);

        // Chimney over the stove, with a slow wisp of smoke.
        if (room.StoveX != int.MinValue)
        {
            float cx = ((room.StoveX + 0.5f) * _tileSize) - 5f;
            float cy = (room.StoveY * _tileSize) - Lift - 6f;
            batch.FillRectangle(new RectangleF(cx - 1f, cy - 1f, 12f, 14f), p.Outline);
            batch.FillRectangle(new RectangleF(cx, cy, 10f, 12f), new ColorRgba(120, 113, 108, 255).WithAlphaFactor(alpha));
            batch.FillRectangle(new RectangleF(cx, cy, 10f, 3f), new ColorRgba(87, 83, 78, 255).WithAlphaFactor(alpha));
            for (int k = 0; k < 3; k++)
            {
                float phase = ((time * 0.45f) + (k * 0.33f)) % 1f;
                float r = 2.5f + (phase * 4f);
                byte smoke = (byte)(110 * (1f - phase));
                batch.FillCircle(new Vector2(cx + 5f + (MathF.Sin((time * 1.3f) + k) * 3f), cy - 3f - (phase * 22f)), r, new ColorRgba(210, 210, 215, smoke).WithAlphaFactor(alpha), 10);
            }
        }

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

    private void DrawTileRoof(GeometryBatch batch, BuildingGrid grid, in RoofRoom room, float alpha)
    {
        RoofPalette p = RoofPalette.For(room.Style).Faded(alpha);
        for (int i = room.TileStart; i < room.TileStart + room.TileCount; i++)
        {
            (int tx, int ty) = _roomTiles[i];
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int wx = tx + dx;
                    int wy = ty + dy;
                    bool boundary = grid.IsRoomBoundaryAt(wx, wy);
                    if (((dx != 0 || dy != 0) && !boundary) || grid.IsNoRoofAt(wx, wy))
                    {
                        continue;
                    }

                    ColorRgba col = (wy & 1) == 0 ? p.Light : p.Dark;
                    batch.FillRectangle(new RectangleF(wx * _tileSize, (wy * _tileSize) - 6f, _tileSize, _tileSize), col);
                }
            }
        }
    }

    private readonly record struct RoofPalette(ColorRgba Light, ColorRgba Dark, ColorRgba Line, ColorRgba Ridge, ColorRgba Fascia, ColorRgba Outline, ColorRgba Snow)
    {
        public RoofPalette Faded(float alpha) => new(
            this.Light.WithAlphaFactor(alpha),
            this.Dark.WithAlphaFactor(alpha),
            this.Line.WithAlphaFactor(alpha),
            this.Ridge.WithAlphaFactor(alpha),
            this.Fascia.WithAlphaFactor(alpha),
            this.Outline.WithAlphaFactor(alpha),
            this.Snow.WithAlphaFactor(alpha));

        public static RoofPalette For(RoofStyle style) => style switch
        {
            RoofStyle.Thatch => new(new(176, 148, 82), new(138, 112, 58), new(112, 90, 46), new(96, 76, 38), new(92, 70, 40), new(58, 44, 26), default),
            RoofStyle.SnowSlate => new(new(100, 110, 124), new(71, 80, 94), new(56, 63, 75), new(226, 232, 240), new(64, 58, 54), new(36, 40, 48), new(236, 241, 247)),
            RoofStyle.FlatClay => new(new(214, 178, 122), new(176, 138, 86), new(190, 154, 104), new(150, 112, 66), new(150, 108, 62), new(96, 66, 36), default),
            RoofStyle.Metal => new(new(148, 156, 166), new(110, 118, 130), new(92, 100, 112), new(180, 188, 198), new(78, 84, 94), new(44, 48, 56), default),
            RoofStyle.Shingle or _ => new(new(170, 76, 56), new(132, 54, 40), new(108, 42, 32), new(92, 36, 28), new(98, 64, 40), new(58, 26, 20), default),
        };
    }
}
