// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building;
using static Carbon.Desktop.Rendering.World.Terrain.RoofRenderer;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>
/// The roof seen from above: two shingled slopes under a ridge cap (the lit one faces north or west), or a flat clay
/// roof with a parapet, and the chimney over the stove. Shingles are a shade line per row and staggered joints in
/// clusters; a roof too large for its quad budget draws larger shingles, never bare patches. On a snowed house
/// <see cref="RoofSnowPainter"/> draws the snow.
/// </summary>
internal sealed class RoofSurfaceRenderer
{
    /// <summary>UI: height of one shingle row in world pixels (larger on very deep roofs).</summary>
    internal const float RowHeight = 6f;

    private const float ShingleWidth = 8f;
    private const int Cluster = 3;          // joints are drawn or left out in clusters of this many
    private const float DrawnShare = 0.66f; // joints and highlights per shingle, rounded up for the budget
    private const float Lift = 7f;   // the roof floats above the wall tops (2.5D)
    private const float Eave = 3f;   // overhang past the walls
    private const float SmokeSeconds = 2.2f;
    private const float SmokeRise = 24f;

    private readonly float _tileSize;
    private readonly Vector2[] _poly = new Vector2[3];

    // The roof of each irregular room as rectangles of tiles, laid out once per grid revision: runs of one row, joined
    // with the equal runs below. Only a row over a front is shorter than its tiles, so it joins nothing.
    private readonly List<(int X0, int X1, int Row, int Rows, bool Front)> _runs = [];
    private readonly List<(int Start, int Count, bool RidgeX, float Mid)> _rooms = [];
    private readonly List<(int Y, int X)> _cells = [];
    private readonly HashSet<(int X, int Y)> _seen = [];

    /// <summary>Initializes a new instance of the <see cref="RoofSurfaceRenderer"/> class.</summary>
    /// <param name="tileSize">Tile edge in world pixels.</param>
    public RoofSurfaceRenderer(float tileSize) => _tileSize = tileSize;

    /// <summary>Draws the roof of a rectangular room, spending at most <paramref name="budget"/> quads.</summary>
    public void DrawRect(
        GeometryBatch batch, in RoofRoom room, float x0, float y0, float x1, float y1, float time, float alpha, int budget, bool joints, bool snowed)
    {
        RoofPalette p = RoofPalette.For(room.Style).Faded(alpha);
        float left = x0 - Eave;
        float right = x1 + Eave;
        float top = y0 - Lift - Eave;
        float bottom = y1 - HouseFrontLayout.Height;
        float w = right - left;
        float h = bottom - top;
        budget -= 10; // edge, outline and ridge
        if (room.StoveX != int.MinValue)
        {
            budget -= 8;
        }

        if (room.DoorX != int.MinValue && room.DoorY != room.MaxY)
        {
            budget -= 5;
        }

        if (room.Style == RoofStyle.FlatClay)
        {
            DrawFlat(batch, in p, left, top, w, h);
            if (snowed)
            {
                RoofSnowPainter.Rim(batch, left, top, w, h, alpha);
            }
        }
        else
        {
            DrawGable(batch, in room, in p, left, top, w, h, budget, alpha, joints, snowed);
        }

        // The eave edge and the outline.
        batch.FillRectangle(new RectangleF(left, bottom - 2f, w, 2f), p.Fascia);
        batch.FillRectangle(new RectangleF(left - 1f, top - 1f, w + 2f, 1f), p.Outline);
        batch.FillRectangle(new RectangleF(left - 1f, bottom, w + 2f, 1f), p.Outline);
        batch.FillRectangle(new RectangleF(left - 1f, top, 1f, h), p.Outline);
        batch.FillRectangle(new RectangleF(right, top, 1f, h), p.Outline);

        // Entrances on the side or back walls are hidden under the roof: mark them with a small awning and door.
        if (room.DoorX != int.MinValue && room.DoorY != room.MaxY)
        {
            this.DrawSideEntrance(batch, in room, p, alpha);
        }

        if (room.StoveX != int.MinValue)
        {
            this.DrawChimney(batch, in room, in p, time, alpha);
        }
    }

    public void Clear()
    {
        _runs.Clear();
        _rooms.Clear();
    }

    /// <summary>Lays out the next room, in room order: each tile under its roof once, its south front left open.</summary>
    /// <param name="grid">The building grid.</param>
    /// <param name="room">The room.</param>
    /// <param name="floor">The room's floor tiles.</param>
    /// <param name="fronts">The south walls that show a front.</param>
    public void AddRoom(BuildingGrid grid, in RoofRoom room, ReadOnlySpan<(int X, int Y)> floor, ReadOnlySpan<HouseFrontLayout.Span> fronts)
    {
        int start = _runs.Count;
        if (!room.IsRectangular)
        {
            _cells.Clear();
            _seen.Clear();
            for (int i = 0; i < floor.Length; i++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int x = floor[i].X + dx;
                        int y = floor[i].Y + dy;
                        if (((dx == 0 && dy == 0) || grid.IsRoomBoundaryAt(x, y)) && !grid.IsNoRoofAt(x, y) && _seen.Add((x, y)))
                        {
                            _cells.Add((y, x));
                        }
                    }
                }
            }

            _cells.Sort();
            for (int i = 0; i < _cells.Count; i++)
            {
                (int y, int x) = _cells[i];
                bool front = IsFront(fronts, x, y);
                if (_runs.Count > start && _runs[^1].Row == y && _runs[^1].X1 == x && _runs[^1].Front == front)
                {
                    _runs[^1] = (_runs[^1].X0, x + 1, y, 1, front);
                }
                else
                {
                    _runs.Add((x, x + 1, y, 1, front));
                }
            }

            this.JoinRows(start);
        }

        // The ridge of an irregular roof runs along the long side of its bounds.
        bool ridgeX = room.MaxX - room.MinX >= room.MaxY - room.MinY;
        float mid = ridgeX
            ? ((room.MinY + room.MaxY + 1) * _tileSize * 0.5f) - Lift
            : (room.MinX + room.MaxX + 1) * _tileSize * 0.5f;
        _rooms.Add((start, _runs.Count - start, ridgeX, mid));
    }

    // Joins the runs of a room that lie under one another: fewer, larger rectangles spend the budget on shingles.
    private void JoinRows(int start)
    {
        int kept = start;
        for (int i = start; i < _runs.Count; i++)
        {
            (int x0, int x1, int row, int rows, bool front) = _runs[i];
            int above = kept - 1;
            while (above >= start && !(_runs[above].X0 == x0 && _runs[above].X1 == x1 && _runs[above].Row + _runs[above].Rows == row))
            {
                above--;
            }

            if (above >= start && !front && !_runs[above].Front)
            {
                _runs[above] = (x0, x1, _runs[above].Row, _runs[above].Rows + rows, false);
            }
            else
            {
                _runs[kept++] = _runs[i];
            }
        }

        _runs.RemoveRange(kept, _runs.Count - kept);
    }

    /// <summary>Draws the roof of an irregular room, spending at most <paramref name="budget"/> quads.</summary>
    public void DrawRuns(GeometryBatch batch, int room, RoofStyle style, float alpha, int budget, bool joints, bool snowed)
    {
        RoofPalette p = RoofPalette.For(style).Faded(alpha);
        (int start, int count, bool ridgeX, float mid) = _rooms[room];
        float area = 0f;
        float height = 0f;
        int bottomRow = int.MinValue;
        for (int i = start; i < start + count; i++)
        {
            float tall = this.HeightOf(i);
            bottomRow = Math.Max(bottomRow, _runs[i].Row + _runs[i].Rows);
            area += (_runs[i].X1 - _runs[i].X0) * _tileSize * tall;
            height += tall;
        }

        budget -= count * (snowed ? 8 : 4); // two halves and two ridge quads at most, and the snow over them
        float snowLine = snowed ? (_runs[start].Row * _tileSize) - Lift + 1f + this.SnowDepth(style, bottomRow - _runs[start].Row, ridgeX) : float.MinValue;
        (float rowHeight, float shingle) = ShingleSize(area, height, budget, joints, LinesPerRow(in p));
        for (int i = start; i < start + count; i++)
        {
            (int x0, int x1, int row, _, _) = _runs[i];
            float tall = this.HeightOf(i);
            float x = x0 * _tileSize;
            float width = (x1 - x0) * _tileSize;
            float y = (row * _tileSize) - Lift + 1f;
            float lit = Math.Clamp(ridgeX ? mid - y : mid - x, 0f, ridgeX ? tall : width);
            if (lit > 0f)
            {
                Fill(batch, x, y, ridgeX ? width : lit, ridgeX ? lit : tall, p.Light);
            }

            if (lit < (ridgeX ? tall : width))
            {
                Fill(batch, ridgeX ? x : x + lit, ridgeX ? y + lit : y, ridgeX ? width : width - lit, ridgeX ? tall - lit : tall, p.Dark);
            }

            Shingles(batch, new RectangleF(x, y, width, tall), rowHeight, shingle, joints, style == RoofStyle.Thatch, in p, ref budget);
            RoofSnowPainter.Run(batch, x, y, width, tall, snowLine, alpha);
            if (ridgeX ? mid >= y && mid < y + tall : mid > x && mid < x + width)
            {
                Fill(batch, ridgeX ? x : mid - 2f, ridgeX ? mid - 2f : y, ridgeX ? width : 2f, ridgeX ? 2f : tall, p.Ridge);
                Fill(batch, ridgeX ? x : mid, ridgeX ? mid : y, ridgeX ? width : 2f, ridgeX ? 2f : tall, p.Fascia);
            }
        }
    }

    // The snow of an irregular roof, from the top of its first row: a rim on a clay roof, a cap on any other.
    private float SnowDepth(RoofStyle style, int rows, bool ridgeX) =>
        style == RoofStyle.FlatClay ? RoofSnowPainter.RimDepth : MathF.Floor(rows * _tileSize * RoofSnowPainter.DepthShare(ridgeX));

    private float HeightOf(int run) =>
        _runs[run].Front ? _tileSize + Lift - 1f - HouseFrontLayout.Height : _runs[run].Rows * _tileSize;

    private static bool IsFront(ReadOnlySpan<HouseFrontLayout.Span> fronts, int x, int y)
    {
        for (int i = 0; i < fronts.Length; i++)
        {
            if (fronts[i].Row == y && x >= fronts[i].X0 && x < fronts[i].X1)
            {
                return true;
            }
        }

        return false;
    }

    private static void DrawFlat(GeometryBatch batch, in RoofPalette p, float left, float top, float w, float h)
    {
        // A parapet lit from the upper left around a sunken deck: the wall's shadow falls into it along the top and left.
        Fill(batch, left, top, w, h, p.Light);
        Fill(batch, left, top, w, 3f, p.Crest);
        Fill(batch, left, top, 3f, h, p.Crest);
        Fill(batch, left + 6f, top + 6f, w - 12f, h - 12f, p.Dark);
        Fill(batch, left + 6f, top + 6f, w - 12f, 5f, p.Fascia);
        Fill(batch, left + 6f, top + 11f, 4f, h - 17f, p.Fascia);
        Fill(batch, left + 6f, top + h - 7f, w - 12f, 1f, p.Crest);
        Fill(batch, left + w - 7f, top + 6f, 1f, h - 12f, p.Crest);

        // A hatch with its ladder top, two water spouts, a pair of jars and patches of new clay.
        float hx = left + (w * 0.62f);
        float hy = top + (h * 0.3f);
        Fill(batch, hx - 1f, hy - 1f, 16f, 14f, p.Outline);
        Fill(batch, hx, hy, 14f, 12f, p.Fascia);
        Fill(batch, hx, hy, 14f, 2f, p.Crest);
        Fill(batch, hx + 4f, hy + 2f, 1f, 9f, p.Line);
        Fill(batch, hx + 9f, hy + 2f, 1f, 9f, p.Line);
        Fill(batch, left + 8f, top + h - 2f, 4f, 6f, p.Fascia);
        Fill(batch, left + w - 12f, top + h - 2f, 4f, 6f, p.Fascia);

        float jx = left + 15f;
        float jy = top + h - 22f;
        for (int i = 0; i < 2; i++)
        {
            float x = jx + (i * 9f);
            float y = jy + (i * 3f);
            Fill(batch, x, y + 1f, 8f, 8f, p.Outline);
            Fill(batch, x + 1f, y + 2f, 6f, 6f, p.Line);
            Fill(batch, x + 2f, y + 2f, 3f, 2f, p.Crest);
        }

        for (int i = 0; i < 2; i++)
        {
            float px = left + (w * (i == 0 ? 0.24f : 0.5f));
            float py = top + (h * (i == 0 ? 0.3f : 0.68f));
            Fill(batch, px, py, 14f, 3f, p.Line);
            Fill(batch, px + 5f, py + 3f, 12f, 3f, p.Line);
            Fill(batch, px + 2f, py - 1f, 9f, 1f, p.Light);
        }
    }

    private static void DrawGable(
        GeometryBatch batch, in RoofRoom room, in RoofPalette p, float left, float top, float w, float h, int budget, float alpha, bool joints, bool snowed)
    {
        // The ridge runs along the long side; the slope facing north or west is lit, the other in shade. Shingle rows
        // run across the screen on every roof: vertical rows read as stripes.
        bool ridgeX = w >= h;
        float half = MathF.Floor((ridgeX ? h : w) * 0.5f);
        if (ridgeX)
        {
            Fill(batch, left, top, w, half, p.Light);
            Fill(batch, left, top + half, w, h - half, p.Dark);
        }
        else
        {
            Fill(batch, left, top, half, h, p.Light);
            Fill(batch, left + half, top, w - half, h, p.Dark);
        }

        // Snow lies on the lit slope of a long roof; a tall one holds it across the top, deeper on the lit side.
        float depth = snowed ? MathF.Floor(h * RoofSnowPainter.DepthShare(ridgeX)) : 0f;
        float shadeDepth = ridgeX ? depth : MathF.Floor(depth * 0.6f);
        if (snowed)
        {
            budget -= RoofSnowPainter.Cap(batch, left, top, w, ridgeX ? w : MathF.Floor(w * 0.5f), depth, shadeDepth, alpha);
        }

        bool thatch = room.Style == RoofStyle.Thatch;
        (float row, float shingle) = ShingleSize(w * (h - depth), h - depth, budget, joints, LinesPerRow(in p));
        if (ridgeX)
        {
            Shingles(batch, new RectangleF(left, top + depth, w, h - depth - 2f), row, shingle, joints, thatch, in p, ref budget);
        }
        else
        {
            Shingles(batch, new RectangleF(left, top + depth, half, h - depth - 2f), row, shingle, joints, thatch, in p, ref budget);
            Shingles(batch, new RectangleF(left + half, top + shadeDepth, w - half, h - shadeDepth - 2f), row, shingle, joints, thatch, in p, ref budget);
        }

        // Ridge cap: a lit side and a dark one.
        ColorRgba shadeSide = p.Fascia;
        ColorRgba litSide = snowed ? RoofSnowPainter.Snow.WithAlphaFactor(alpha) : p.Ridge;
        if (ridgeX)
        {
            Fill(batch, left, top + half - 2f, w, 2f, litSide);
            Fill(batch, left, top + half, w, 2f, shadeSide);
        }
        else
        {
            Fill(batch, left + half - 2f, top, 2f, h, litSide);
            Fill(batch, left + half, top, 2f, h, shadeSide);
        }
    }

    // A course with a lit edge under its row line costs a second quad.
    private static int LinesPerRow(in RoofPalette p) => p.Sheen.A > 0 ? 2 : 1;

    // The shingle of a roof of `area` square pixels and `height` rows of pixels: the smallest one the budget pays for.
    private static (float Row, float Shingle) ShingleSize(float area, float height, int budget, bool joints, int linesPerRow)
    {
        float scale = 1f;
        while (scale < 6f)
        {
            float row = MathF.Ceiling(RowHeight * scale);
            float shingle = MathF.Ceiling(ShingleWidth * scale);
            float cost = (linesPerRow * height / row) + (joints ? DrawnShare * area / (row * shingle) : 0f);
            if (cost <= budget)
            {
                break;
            }

            scale *= 1.1f;
        }

        return (MathF.Ceiling(RowHeight * scale), MathF.Ceiling(ShingleWidth * scale));
    }

    // Rows and joints lie on a grid of the world, so the runs of one roof line up. Every second row is shifted by half a
    // shingle. About six joint clusters in ten are drawn, and no column of clusters stays bare for more than three rows.
    private static void Shingles(
        GeometryBatch batch, RectangleF area, float row, float shingle, bool joints, bool thatch, in RoofPalette p, ref int budget)
    {
        float right = area.X + area.Width;
        float bottom = area.Y + area.Height;
        ColorRgba highlight = p.Ridge.WithAlphaFactor(0.4f);
        for (int r = (int)MathF.Floor(area.Y / row); r * row < bottom && budget > 0; r++)
        {
            float y = MathF.Max(r * row, area.Y);
            if (r * row > area.Y)
            {
                Fill(batch, area.X, y - 1f, area.Width, 1f, p.Line);
                budget--;
                if (p.Sheen.A > 0)
                {
                    Fill(batch, area.X, y, area.Width, 1f, p.Sheen);
                    budget--;
                }
            }

            float depth = MathF.Min((r * row) + (thatch ? row + 3f : row - 1f), bottom) - y;
            if (!joints || depth < 2f)
            {
                continue;
            }

            float shift = (r & 1) * MathF.Floor(shingle * 0.5f);
            int first = (int)MathF.Ceiling((area.X + 2f - shift) / shingle);
            int last = (int)MathF.Floor((right - 3f - shift) / shingle);
            for (int c = first; c <= last && budget > 0; c++)
            {
                int cluster = (int)MathF.Floor(c / (float)Cluster);

                // A cluster cut down to one joint by the roof's edge would be a loose tick.
                int inRange = Math.Min(last, (cluster * Cluster) + Cluster - 1) - Math.Max(first, cluster * Cluster) + 1;
                if (inRange < 2 || !Drawn(cluster, r))
                {
                    continue;
                }

                float x = (c * shingle) + shift;
                Fill(batch, x, y, 1f, depth, p.Line);
                budget--;
                // A lit shingle is a fleck; on a large roof's wide shingles it would read as a hatch.
                if (shingle <= 2f * ShingleWidth && c == cluster * Cluster && Mix(cluster, r) % 11u == 0u && budget > 0)
                {
                    Fill(batch, x + 1f, y, shingle - 1f, depth, highlight);
                    budget--;
                }
            }
        }
    }

    private static bool Drawn(int cluster, int row) =>
        ((row + (int)(Mix(cluster, 0) % 4u)) & 3) == 0 || Mix(cluster, row) % 100u < 47u;

    private static uint Mix(int x, int y)
    {
        unchecked
        {
            uint h = ((uint)x * 0x9E3779B1u) ^ ((uint)y * 0x85EBCA77u);
            h = (h ^ (h >> 15)) * 0x2C1B3C6Du;
            return h ^ (h >> 13);
        }
    }

    private static void Fill(GeometryBatch batch, float x, float y, float width, float height, ColorRgba color) =>
        batch.FillRectangle(new RectangleF(x, y, width, height), color);

    private void DrawChimney(GeometryBatch batch, in RoofRoom room, in RoofPalette p, float time, float alpha)
    {
        float cx = ((room.StoveX + 0.5f) * _tileSize) - 6f;
        float cy = (room.StoveY * _tileSize) - Lift - 6f;
        batch.FillRectangle(new RectangleF(cx - 1f, cy - 1f, 14f, 16f), p.Outline);
        batch.FillRectangle(new RectangleF(cx, cy + 3f, 8f, 11f), FacadeRenderer.Stone.WithAlphaFactor(alpha));
        batch.FillRectangle(new RectangleF(cx + 8f, cy + 3f, 4f, 11f), FacadeRenderer.StoneShade.WithAlphaFactor(alpha));
        batch.FillRectangle(new RectangleF(cx - 1f, cy - 1f, 14f, 4f), new ColorRgba(176, 180, 190, 255).WithAlphaFactor(alpha));
        batch.FillRectangle(new RectangleF(cx + 3f, cy, 6f, 2f), p.Outline);

        // Three square puffs that grow as they rise.
        for (int k = 0; k < 3; k++)
        {
            float phase = ((time / SmokeSeconds) + (k / 3f)) % 1f;
            float size = 4f + (4f * phase);
            float x = cx + 6f - (size * 0.5f) + (phase * 7f);
            float y = cy - 4f - (phase * SmokeRise) - (size * 0.5f);
            batch.FillRectangle(new RectangleF(x, y, size, size), new ColorRgba(214, 216, 224, (byte)(150f * (1f - phase))).WithAlphaFactor(alpha));
        }
    }

    private void DrawSideEntrance(GeometryBatch batch, in RoofRoom room, in RoofPalette p, float alpha)
    {
        float tx = room.DoorX * _tileSize;
        float ty = room.DoorY * _tileSize;
        float s = _tileSize;
        ColorRgba door = FacadeRenderer.WoodDoor.WithAlphaFactor(alpha);
        ColorRgba frame = FacadeRenderer.Frame.WithAlphaFactor(alpha);
        if (room.DoorX == room.MinX || room.DoorX == room.MaxX)
        {
            // West or east wall: the door leaf seen edge-on under a little lean-to roof.
            bool west = room.DoorX == room.MinX;
            float ox = west ? tx - 7f : tx + s - 5f;
            float roof = west ? ox - 4f : ox - 2f;
            batch.FillRectangle(new RectangleF(ox - 1f, ty + 3f, 14f, s - 2f), frame);
            batch.FillRectangle(new RectangleF(ox + 1f, ty + 5f, 10f, s - 6f), door);
            batch.FillRectangle(new RectangleF(roof - 1f, ty - 4f, 20f, 10f), p.Outline);
            batch.FillRectangle(new RectangleF(roof, ty - 3f, 18f, 8f), p.Dark);
            batch.FillRectangle(new RectangleF(roof, ty - 3f, 18f, 3f), p.Light);
        }
        else
        {
            // North wall: a gabled porch roof poking out over the door.
            _poly[0] = new Vector2(tx - 4f, ty + 2f);
            _poly[1] = new Vector2(tx + s + 4f, ty + 2f);
            _poly[2] = new Vector2(tx + (s * 0.5f), ty - 12f);
            batch.FillConvexPolygon(_poly, p.Light);
            batch.FillRectangle(new RectangleF(tx + 6f, ty - 2f, s - 12f, 6f), door);
        }
    }

    /// <summary>
    /// The colours of one roof style: at most a lit and a shaded value, their row line, ridge, edge and outline, the
    /// crest of a parapet, and the lit edge under each row line of a roof laid in hard courses.
    /// </summary>
    private readonly record struct RoofPalette(ColorRgba Light, ColorRgba Dark, ColorRgba Line, ColorRgba Ridge, ColorRgba Fascia, ColorRgba Outline, ColorRgba Crest, ColorRgba Sheen)
    {
        public RoofPalette Faded(float alpha) => new(
            this.Light.WithAlphaFactor(alpha),
            this.Dark.WithAlphaFactor(alpha),
            this.Line.WithAlphaFactor(alpha),
            this.Ridge.WithAlphaFactor(alpha),
            this.Fascia.WithAlphaFactor(alpha),
            this.Outline.WithAlphaFactor(alpha),
            this.Crest.WithAlphaFactor(alpha),
            this.Sheen.WithAlphaFactor(alpha));

        public static RoofPalette For(RoofStyle style) => style switch
        {
            RoofStyle.Thatch => new(new(190, 160, 90), new(146, 116, 66), new(110, 84, 52), new(222, 196, 124), new(92, 68, 44), new(40, 30, 26), default, default),
            RoofStyle.Slate => new(
                new(90, 100, 132), new(60, 66, 96), new(28, 30, 52), new(146, 164, 206), new(36, 38, 60), new(16, 18, 32), default, new(150, 168, 208, 62)),
            RoofStyle.FlatClay => new(new(212, 168, 110), new(182, 138, 92), new(160, 112, 76), new(232, 196, 140), new(132, 90, 62), new(58, 40, 34), new(240, 208, 156), default),
            RoofStyle.Metal => new(new(148, 158, 170), new(106, 114, 132), new(78, 84, 104), new(196, 206, 218), new(68, 72, 90), new(28, 32, 46), default, default),
            RoofStyle.Shingle or _ => new(new(182, 82, 58), new(136, 56, 50), new(86, 28, 40), new(222, 122, 76), new(90, 40, 40), new(46, 20, 28), default, default),
        };
    }
}
