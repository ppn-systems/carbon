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
/// roof with a parapet, and the chimney over the stove. Shingle rows are a shade line each; the joints between shingles
/// come in clusters, as many as the quad budget of the house leaves.
/// </summary>
internal sealed class RoofSurfaceRenderer
{
    /// <summary>UI: height of one shingle row in world pixels (larger on very deep roofs).</summary>
    internal const float RowHeight = 6f;

    private const int MaxRows = 22;
    private const float ShingleWidth = 8f;
    private const float Lift = 7f;   // the roof floats above the wall tops (2.5D)
    private const float Eave = 3f;   // overhang past the walls
    private const float SmokeSeconds = 2.2f;
    private const float SmokeRise = 24f;

    private readonly float _tileSize;
    private readonly Vector2[] _poly = new Vector2[3];

    // The roof of each irregular room as horizontal runs of tiles, laid out once per grid revision.
    private readonly List<(int X0, int X1, int Row, bool Front)> _runs = [];
    private readonly List<(int Start, int Count)> _rooms = [];
    private readonly List<(int Y, int X)> _cells = [];
    private readonly HashSet<(int X, int Y)> _seen = [];

    /// <summary>Initializes a new instance of the <see cref="RoofSurfaceRenderer"/> class.</summary>
    /// <param name="tileSize">Tile edge in world pixels.</param>
    public RoofSurfaceRenderer(float tileSize) => _tileSize = tileSize;

    /// <summary>Draws the roof of a rectangular room, spending at most <paramref name="budget"/> quads.</summary>
    public void DrawRect(GeometryBatch batch, in RoofRoom room, float x0, float y0, float x1, float y1, float time, float alpha, int budget)
    {
        RoofPalette p = RoofPalette.For(room.Style).Faded(alpha);
        float left = x0 - Eave;
        float right = x1 + Eave;
        float top = y0 - Lift - Eave;
        float bottom = y1 - FacadeRenderer.Height;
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
        }
        else
        {
            DrawGable(batch, in room, in p, left, top, w, h, budget, alpha);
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
    public void AddRoom(BuildingGrid grid, in RoofRoom room, ReadOnlySpan<(int X, int Y)> floor, ReadOnlySpan<FacadeRenderer.Span> fronts)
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
                    _runs[^1] = (_runs[^1].X0, x + 1, y, front);
                }
                else
                {
                    _runs.Add((x, x + 1, y, front));
                }
            }
        }

        _rooms.Add((start, _runs.Count - start));
    }

    /// <summary>Draws the roof of an irregular room, spending at most <paramref name="budget"/> quads on its rows.</summary>
    public void DrawRuns(GeometryBatch batch, int room, RoofStyle style, float alpha, int budget)
    {
        RoofPalette p = RoofPalette.For(style).Faded(alpha);
        (int start, int count) = _rooms[room];
        int lines = count == 0 ? 0 : Math.Clamp((budget / count) - 1, 0, (int)(_tileSize / RowHeight));
        for (int i = start; i < start + count; i++)
        {
            (int x0, int x1, int row, bool front) = _runs[i];
            float height = front ? _tileSize + Lift - 1f - FacadeRenderer.Height : _tileSize;
            float x = x0 * _tileSize;
            float width = (x1 - x0) * _tileSize;
            float y = (row * _tileSize) - Lift + 1f;
            batch.FillRectangle(new RectangleF(x, y, width, height), (row & 1) == 0 ? p.Light : p.Dark);
            float step = MathF.Max(RowHeight, _tileSize / (lines + 1));
            for (int line = 1; line <= lines && line * step <= height; line++)
            {
                batch.FillRectangle(new RectangleF(x, y + (line * step) - 1f, width, 1f), p.Line);
            }
        }
    }

    private static bool IsFront(ReadOnlySpan<FacadeRenderer.Span> fronts, int x, int y)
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
        Fill(batch, left, top, w, 3f, p.Snow);
        Fill(batch, left, top, 3f, h, p.Snow);
        Fill(batch, left + 6f, top + 6f, w - 12f, h - 12f, p.Dark);
        Fill(batch, left + 6f, top + 6f, w - 12f, 5f, p.Fascia);
        Fill(batch, left + 6f, top + 11f, 4f, h - 17f, p.Fascia);
        Fill(batch, left + 6f, top + h - 7f, w - 12f, 1f, p.Snow);
        Fill(batch, left + w - 7f, top + 6f, 1f, h - 12f, p.Snow);

        // A hatch with its ladder top, two water spouts, a pair of jars and patches of new clay.
        float hx = left + (w * 0.62f);
        float hy = top + (h * 0.3f);
        Fill(batch, hx - 1f, hy - 1f, 16f, 14f, p.Outline);
        Fill(batch, hx, hy, 14f, 12f, p.Fascia);
        Fill(batch, hx, hy, 14f, 2f, p.Snow);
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
            Fill(batch, x + 2f, y + 2f, 3f, 2f, p.Snow);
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

    private static void DrawGable(GeometryBatch batch, in RoofRoom room, in RoofPalette p, float left, float top, float w, float h, int budget, float alpha)
    {
        // The ridge runs along the long side; the slope facing north or west is lit, the other in shade. Shingle rows
        // run across the screen on every roof: vertical rows read as stripes.
        bool ridgeX = w >= h;
        if (ridgeX)
        {
            float half = MathF.Floor(h * 0.5f);
            Fill(batch, left, top, w, half, p.Light);
            Fill(batch, left, top + half, w, h - half, p.Dark);
        }
        else
        {
            float half = MathF.Floor(w * 0.5f);
            Fill(batch, left, top, half, h, p.Light);
            Fill(batch, left + half, top, w - half, h, p.Dark);
        }

        bool snow = room.Style == RoofStyle.SnowSlate;
        int lumps = snow ? Math.Min((int)(w / 20f), 8) : 0;

        // A row costs up to two quads: a house with much on its front draws wider rows rather than more quads.
        int rows = Math.Clamp((budget - (snow ? lumps + 8 : 0)) / 2, 1, MaxRows);
        float rowHeight = MathF.Max(RowHeight, MathF.Ceiling(h / rows));

        // Snow lies on the lit slope of a long roof down to a lumpy edge, and caps the ridge of the other.
        float snowDepth = snow && ridgeX ? MathF.Floor(h * 0.4f) : 0f;
        ColorRgba rowLight = p.Ridge.WithAlphaFactor(0.3f);
        for (float at = rowHeight; at < h - 2f; at += rowHeight)
        {
            Fill(batch, left, top + at - 1f, w, 1f, p.Line);
            budget--;
            if (at >= snowDepth && at + 1f < h - 2f)
            {
                Fill(batch, left, top + at, w, 1f, rowLight);
                budget--;
            }
        }

        if (snow)
        {
            // A long roof holds snow on its lit slope; a tall one holds it across the top, deeper on the lit side.
            float depth = ridgeX ? snowDepth : MathF.Floor(h * 0.3f);
            Fill(batch, left, top, ridgeX ? w : MathF.Floor(w * 0.5f), depth, p.Snow);
            if (!ridgeX)
            {
                Fill(batch, left + MathF.Floor(w * 0.5f), top, w - MathF.Floor(w * 0.5f), MathF.Floor(depth * 0.6f), p.Snow);
            }

            for (int i = 0; i < lumps; i++)
            {
                float at = (i * w / lumps) + (i * 7 % 9);
                float edge = ridgeX || at < (w * 0.5f) - 12f ? depth : MathF.Floor(depth * 0.6f);
                Fill(batch, left + at, top + edge, 8f + (i * 5 % 7), 2f + (i % 3), p.Snow);
            }

            // Blue shade in the drifts keeps a wide cap from reading as blank paper.
            ColorRgba drift = new ColorRgba(184, 196, 226, 255).WithAlphaFactor(alpha);
            for (int i = 0; i < 3; i++)
            {
                float x = left + (w * (0.1f + (0.3f * i)));
                float y = top + (depth * (i == 1 ? 0.45f : 0.2f));
                Fill(batch, x, y, 16f, 2f, drift);
                Fill(batch, x + 6f, y + 2f, 16f, 2f, drift);
            }

            budget -= lumps + 8;
        }

        Joints(batch, in room, in p, left, top, w, h, rowHeight, ridgeX ? snowDepth + 6f : 0f, budget);

        // Ridge cap: a lit side and a dark one.
        ColorRgba shadeSide = p.Fascia.WithAlphaFactor(alpha);
        ColorRgba litSide = snow ? p.Snow : p.Ridge;
        if (ridgeX)
        {
            float half = MathF.Floor(h * 0.5f);
            Fill(batch, left, top + half - 2f, w, 2f, litSide);
            Fill(batch, left, top + half, w, 2f, shadeSide);
        }
        else
        {
            float half = MathF.Floor(w * 0.5f);
            Fill(batch, left + half - 2f, top, 2f, h, litSide);
            Fill(batch, left + half, top, 2f, h, shadeSide);
        }
    }

    private static void Fill(GeometryBatch batch, float x, float y, float width, float height, ColorRgba color) =>
        batch.FillRectangle(new RectangleF(x, y, width, height), color);

    // Clusters of shingle joints: three in one row and two in the next, shifted by half a shingle. Thatch gets straw.
    private static void Joints(GeometryBatch batch, in RoofRoom room, in RoofPalette p, float left, float top, float w, float h, float rowHeight, float fromTop, int budget)
    {
        int rows = (int)((h - fromTop) / rowHeight) - 1;
        int columns = (int)(w / ShingleWidth) - 4;
        if (rows < 1 || columns < 1)
        {
            return;
        }

        uint hash = unchecked((uint)((room.MinX * 73856093) ^ (room.MinY * 19349663)));
        int firstRow = (int)MathF.Ceiling(fromTop / rowHeight);
        int clusters = budget / 6;
        for (int i = 0; i < clusters; i++)
        {
            hash = unchecked((hash ^ (hash >> 13)) * 0x5BD1E995u);

            // Spread the clusters evenly over the rows, and by hash along them.
            int row = firstRow + (((i * rows) + (int)((hash >> 4) % (uint)rows)) / clusters % rows);
            int column = (int)((hash >> 12) % (uint)columns);
            for (int j = 0; j < 5; j++)
            {
                int r = row + (j / 3);
                float at = ((column + (j % 3)) * ShingleWidth) + ((r & 1) * ShingleWidth * 0.5f) + 3f;
                float depth = room.Style == RoofStyle.Thatch ? rowHeight + 3f : rowHeight - 1f;
                Fill(batch, left + at, top + (r * rowHeight), 1f, MathF.Min(depth, h - (r * rowHeight)), p.Line);
            }

            // One new shingle in the cluster catches the light.
            Fill(batch, left + ((column + 3) * ShingleWidth) + ((row & 1) * ShingleWidth * 0.5f) + 4f, top + (row * rowHeight), ShingleWidth - 1f, rowHeight - 1f, p.Ridge.WithAlphaFactor(0.4f));
        }
    }

    private void DrawChimney(GeometryBatch batch, in RoofRoom room, in RoofPalette p, float time, float alpha)
    {
        float cx = ((room.StoveX + 0.5f) * _tileSize) - 6f;
        float cy = (room.StoveY * _tileSize) - Lift - 6f;
        batch.FillRectangle(new RectangleF(cx - 1f, cy - 1f, 14f, 16f), p.Outline);
        batch.FillRectangle(new RectangleF(cx, cy + 3f, 8f, 11f), new ColorRgba(140, 144, 154, 255).WithAlphaFactor(alpha));
        batch.FillRectangle(new RectangleF(cx + 8f, cy + 3f, 4f, 11f), new ColorRgba(98, 102, 111, 255).WithAlphaFactor(alpha));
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
        ColorRgba door = new ColorRgba(122, 74, 36, 255).WithAlphaFactor(alpha);
        ColorRgba frame = new ColorRgba(62, 39, 22, 255).WithAlphaFactor(alpha);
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

    /// <summary>The colours of one roof style: at most a lit and a shaded value, their row line, ridge, edge and outline.</summary>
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
            RoofStyle.Thatch => new(new(190, 160, 90), new(146, 116, 66), new(110, 84, 52), new(222, 196, 124), new(92, 68, 44), new(40, 30, 26), default),
            RoofStyle.SnowSlate => new(new(112, 122, 140), new(74, 80, 102), new(54, 58, 80), new(170, 182, 204), new(50, 50, 68), new(24, 28, 44), new(232, 238, 248)),
            RoofStyle.FlatClay => new(new(212, 168, 110), new(182, 138, 92), new(160, 112, 76), new(232, 196, 140), new(132, 90, 62), new(58, 40, 34), new(240, 208, 156)),
            RoofStyle.Metal => new(new(148, 158, 170), new(106, 114, 132), new(78, 84, 104), new(196, 206, 218), new(68, 72, 90), new(28, 32, 46), default),
            RoofStyle.Shingle or _ => new(new(182, 82, 58), new(136, 56, 50), new(86, 28, 40), new(222, 122, 76), new(90, 40, 40), new(46, 20, 28), default),
        };
    }
}
