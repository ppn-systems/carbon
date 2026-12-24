// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using static Carbon.Desktop.Rendering.World.Terrain.RoofRenderer;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>
/// The front of a roofed house, facing the camera: a wall of the roof style's material in the strip the roof leaves
/// free, its doors, windows and shop sign, the shadow the house casts, and the window light at night. The layout is
/// computed once per grid change (<see cref="Clear"/>, <see cref="AddRoom"/>); drawing does not allocate.
/// </summary>
internal sealed class FacadeRenderer
{
    /// <summary>UI: height of the front in world pixels; the roof ends this far above the south edge of the house.</summary>
    internal const float Height = 30f;

    /// <summary>UI: night strength above which the windows are lit and light the ground.</summary>
    internal const float LitAt = 0.35f;

    /// <summary>UI: most window lights per house.</summary>
    internal const int MaxLightsPerHouse = 3;

    private const int MaxWindowsPerRoom = 6;
    private const float ShadowLength = 28f;
    private const float LowShadowStrip = 5f;
    private const float FrameSize = 12f;

    private static readonly ColorRgba s_plaster = new(216, 195, 154, 255);
    private static readonly ColorRgba s_beam = new(90, 59, 36, 255);
    private static readonly ColorRgba s_stoneWall = new(140, 144, 154, 255);
    private static readonly ColorRgba s_mortar = new(98, 102, 111, 255);
    private static readonly ColorRgba s_clay = new(201, 154, 99, 255);
    private static readonly ColorRgba s_clayShade = new(172, 126, 82, 255);
    private static readonly ColorRgba s_plinth = new(58, 42, 30, 255);
    private static readonly ColorRgba s_wallLight = new(255, 242, 205, 80);
    private static readonly ColorRgba s_wallShade = new(32, 30, 62, 70);
    private static readonly ColorRgba s_frame = new(62, 39, 22, 255);
    private static readonly ColorRgba s_glass = new(43, 58, 85, 255);
    private static readonly ColorRgba s_glint = new(143, 180, 216, 255);
    private static readonly ColorRgba s_glassLit = new(255, 198, 107, 255);
    private static readonly ColorRgba s_glassCore = new(255, 230, 168, 255);
    private static readonly ColorRgba s_eaveShadow = new(0, 0, 0, 85);
    private static readonly ColorRgba s_woodDoor = new(122, 74, 36, 255);
    private static readonly ColorRgba s_stoneDoor = new(118, 124, 136, 255);
    private static readonly ColorRgba s_metalDoor = new(91, 98, 112, 255);
    private static readonly ColorRgba s_doorDark = new(26, 18, 12, 255);
    private static readonly ColorRgba s_brass = new(224, 202, 152, 255);
    private static readonly ColorRgba s_outline = new(20, 24, 36, 255);
    private static readonly ColorRgba s_iron = new(55, 60, 68, 255);
    private static readonly ColorRgba s_coin = new(238, 160, 52, 255);
    private static readonly ColorRgba s_coinLight = new(255, 214, 110, 255);

    private readonly float _tileSize;
    private readonly List<Front> _fronts = new(64);
    private readonly List<Span> _spans = new(96);
    private readonly List<Window> _windows = new(192);
    private readonly List<(int Row, int Column)> _scratch = new(64);
    private readonly HashSet<(int X, int Y)> _seen = new(256);
    private readonly Vector2[] _poly = new Vector2[4];

    /// <summary>Initializes a new instance of the <see cref="FacadeRenderer"/> class.</summary>
    /// <param name="tileSize">Tile edge in world pixels.</param>
    public FacadeRenderer(float tileSize) => _tileSize = tileSize;

    /// <summary>A run of south wall that faces the open: columns <see cref="X0"/> (inclusive) to <see cref="X1"/> (exclusive) of one row.</summary>
    internal readonly record struct Span(int X0, int X1, int Row);

    /// <summary>A window of a front: the centre of its frame, and whether it stays dark at night.</summary>
    internal readonly record struct Window(float X, float Y, bool Dark);

    // The front of one room: its spans, windows and the tile its sign hangs on.
    private readonly record struct Front(int SpanStart, int SpanCount, int WindowStart, int WindowCount, int SignColumn, int SignRow);

    /// <summary>Gets the spans of the front of room <paramref name="room"/>.</summary>
    internal ReadOnlySpan<Span> SpansOf(int room) =>
        System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_spans).Slice(_fronts[room].SpanStart, _fronts[room].SpanCount);

    /// <summary>Gets the windows of the front of room <paramref name="room"/>.</summary>
    internal ReadOnlySpan<Window> WindowsOf(int room) =>
        System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_windows).Slice(_fronts[room].WindowStart, _fronts[room].WindowCount);

    /// <summary>Gets the column the sign of room <paramref name="room"/> hangs on, or <see cref="int.MinValue"/>.</summary>
    internal int SignColumnOf(int room) => _fronts[room].SignColumn;

    /// <summary>Forgets every front.</summary>
    public void Clear()
    {
        _fronts.Clear();
        _spans.Clear();
        _windows.Clear();
    }

    /// <summary>Lays out the front of the next room, in room order.</summary>
    /// <param name="grid">The building grid.</param>
    /// <param name="room">The room.</param>
    /// <param name="floor">The room's floor tiles.</param>
    /// <param name="roofed">Every floor and door tile under some roof.</param>
    public void AddRoom(BuildingGrid grid, in RoofRoom room, ReadOnlySpan<(int X, int Y)> floor, IReadOnlyDictionary<(int X, int Y), int> roofed)
    {
        // A south wall tile is a boundary with no roof or wall south of it.
        _scratch.Clear();
        _seen.Clear();
        for (int i = 0; i < floor.Length; i++)
        {
            (int fx, int fy) = floor[i];
            for (int dy = 0; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int x = fx + dx;
                    int y = fy + dy;
                    if (grid.IsRoomBoundaryAt(x, y) && !grid.IsNoRoofAt(x, y) && !grid.IsRoomBoundaryAt(x, y + 1) &&
                        !roofed.ContainsKey((x, y + 1)) && _seen.Add((x, y)))
                    {
                        _scratch.Add((y, x));
                    }
                }
            }
        }

        _scratch.Sort();
        int spanStart = _spans.Count;
        for (int i = 0; i < _scratch.Count; i++)
        {
            (int row, int column) = _scratch[i];
            if (_spans.Count > spanStart && _spans[^1].Row == row && _spans[^1].X1 == column)
            {
                _spans[^1] = _spans[^1] with { X1 = column + 1 };
            }
            else
            {
                _spans.Add(new Span(column, column + 1, row));
            }
        }

        (int signColumn, int signRow) = this.PlaceSign(grid, in room, spanStart);
        int windowStart = _windows.Count;
        for (int i = spanStart; i < _spans.Count; i++)
        {
            this.PlaceWindows(grid, _spans[i], signColumn, signRow, MaxWindowsPerRoom - (_windows.Count - windowStart));
        }

        _fronts.Add(new Front(spanStart, _spans.Count - spanStart, windowStart, _windows.Count - windowStart, signColumn, signRow));
    }

    /// <summary>Draws the shadow of a house on the ground, before any house is drawn.</summary>
    public void DrawShadow(GeometryBatch batch, int room, in SunShadow.State sun, float alpha)
    {
        ReadOnlySpan<Span> spans = this.SpansOf(room);
        for (int i = 0; i < spans.Length; i++)
        {
            float x0 = spans[i].X0 * _tileSize;
            float x1 = spans[i].X1 * _tileSize;
            float y1 = (spans[i].Row + 1) * _tileSize;

            // No sun state (Low preset): a fixed strip under the front.
            if (sun.Length <= 0f)
            {
                batch.FillRectangle(new RectangleF(x0, y1, x1 - x0, LowShadowStrip), new ColorRgba(18, 22, 40, 70).WithAlphaFactor(alpha));
                continue;
            }

            byte dark = (byte)Math.Clamp(70f * sun.Opacity * alpha, 0f, 255f);
            if (dark == 0)
            {
                continue;
            }

            Vector2 cast = sun.Direction * (ShadowLength * sun.Length);
            _poly[0] = new Vector2(x0, y1 - 4f);
            _poly[1] = new Vector2(x1, y1 - 4f);
            _poly[2] = new Vector2(x1, y1) + cast;
            _poly[3] = new Vector2(x0, y1) + cast;
            batch.FillConvexPolygon(_poly, new ColorRgba(18, 22, 40, dark));
        }
    }

    /// <summary>Draws the front of a room and returns how many quads it took.</summary>
    public int DrawFront(GeometryBatch batch, BuildingGrid grid, int room, in RoofRoom info, float night, float alpha)
    {
        int quads = 0;
        ReadOnlySpan<Span> spans = this.SpansOf(room);
        ReadOnlySpan<Window> windows = this.WindowsOf(room);
        for (int i = 0; i < spans.Length; i++)
        {
            quads += this.DrawWall(batch, spans[i], info.Style, windows, alpha);
            for (int column = spans[i].X0; column < spans[i].X1; column++)
            {
                if (TryGetDoor(grid, column, spans[i].Row, out StructureTile door))
                {
                    quads += this.DrawDoor(batch, column, spans[i].Row, in door, alpha);
                }
            }
        }

        for (int i = 0; i < windows.Length; i++)
        {
            quads += DrawWindow(batch, in windows[i], night > LitAt, alpha);
        }

        Front front = _fronts[room];
        if (front.SignColumn != int.MinValue)
        {
            float cx = (front.SignColumn + 0.5f) * _tileSize;
            quads += DrawSign(batch, info.Emblem, cx, ((front.SignRow + 1) * _tileSize) - Height, alpha);
        }

        // The eave throws its shadow over the top of the front.
        for (int i = 0; i < spans.Length; i++)
        {
            float y = ((spans[i].Row + 1) * _tileSize) - Height;
            batch.FillRectangle(new RectangleF(spans[i].X0 * _tileSize, y, (spans[i].X1 - spans[i].X0) * _tileSize, 4f), s_eaveShadow.WithAlphaFactor(alpha));
            quads++;
        }

        return quads;
    }

    /// <summary>Adds the light of up to <paramref name="budget"/> lit windows of a room and returns how many it added.</summary>
    public int AddLights(List<PointLight> lights, int room, int budget)
    {
        ReadOnlySpan<Window> windows = this.WindowsOf(room);
        int added = 0;
        for (int i = 0; i < windows.Length && added < budget; i++)
        {
            if (!windows[i].Dark)
            {
                lights.Add(new PointLight(new Vector2(windows[i].X, windows[i].Y + 6f), 56f, new ColorRgba(255, 186, 104), 0.55f));
                added++;
            }
        }

        return added;
    }

    private static bool TryGetDoor(BuildingGrid grid, int x, int y, out StructureTile door) =>
        grid.TryGetStructure(x, y, out door) && !door.IsDestroyed && door.Category == StructureCategory.Door;

    // The sign hangs beside the front door (or in the middle of the first front), never on a door.
    private (int Column, int Row) PlaceSign(BuildingGrid grid, in RoofRoom room, int spanStart)
    {
        if (room.Emblem == RoofEmblem.None || _spans.Count == spanStart)
        {
            return (int.MinValue, 0);
        }

        for (int i = spanStart; i < _spans.Count; i++)
        {
            Span span = _spans[i];
            for (int column = span.X0; column < span.X1; column++)
            {
                if (!TryGetDoor(grid, column, span.Row, out _))
                {
                    continue;
                }

                if (column + 1 < span.X1 && !TryGetDoor(grid, column + 1, span.Row, out _))
                {
                    return (column + 1, span.Row);
                }

                if (column - 1 >= span.X0 && !TryGetDoor(grid, column - 1, span.Row, out _))
                {
                    return (column - 1, span.Row);
                }
            }
        }

        Span first = _spans[spanStart];
        int middle = (first.X0 + first.X1 - 1) / 2;
        return TryGetDoor(grid, middle, first.Row, out _) ? (int.MinValue, 0) : (middle, first.Row);
    }

    // One window for every two wall tiles of each run that has neither a door nor the sign, spread evenly over the run.
    private void PlaceWindows(BuildingGrid grid, Span span, int signColumn, int signRow, int budget)
    {
        int run = span.X0;
        for (int column = span.X0; column <= span.X1 && budget > 0; column++)
        {
            bool blocked = column == span.X1 || TryGetDoor(grid, column, span.Row, out _) || (column == signColumn && span.Row == signRow);
            if (!blocked)
            {
                continue;
            }

            int length = column - run;
            int count = Math.Min((length + 1) / 2, budget);
            for (int k = 0; k < count; k++)
            {
                float x = (run + (length * (k + 0.5f) / count)) * _tileSize;
                float y = ((span.Row + 1) * _tileSize) - 15f;
                uint hash = unchecked(((uint)(int)x * 0x9E3779B1u) ^ ((uint)(int)y * 0x85EBCA77u));
                _windows.Add(new Window(x, y, ((hash ^ (hash >> 15)) % 5u) == 0u));
                budget--;
            }

            run = column + 1;
        }
    }

    private int DrawWall(GeometryBatch batch, Span span, RoofStyle style, ReadOnlySpan<Window> windows, float alpha)
    {
        float x = span.X0 * _tileSize;
        float width = (span.X1 - span.X0) * _tileSize;
        float y1 = (span.Row + 1) * _tileSize;
        float y = y1 - Height;
        bool stone = style is RoofStyle.SnowSlate or RoofStyle.Metal;
        ColorRgba wall = stone ? s_stoneWall : style == RoofStyle.FlatClay ? s_clay : s_plaster;

        Fill(batch, x, y, width, Height, wall, alpha);
        Fill(batch, x, y + 4f, width, 2f, s_wallLight, alpha);
        Fill(batch, x, y1 - 8f, width, 5f, s_wallShade.WithAlphaFactor(0.5f), alpha);
        int quads = 3;

        if (stone)
        {
            // Two courses with staggered joints, one every second stone of the run.
            Fill(batch, x, y + 11f, width, 1f, s_mortar, alpha);
            Fill(batch, x, y + 19f, width, 1f, s_mortar, alpha);
            quads += 2;
            int joints = Math.Min((int)(width / 16f), 18);
            float step = width / joints;
            for (int i = 0; i < joints; i++)
            {
                int course = i * 2 % 3;
                Fill(batch, x + (i * step) + 7f, y + 4f + (course * 8f), 1f, 7f, s_mortar, alpha);
                quads++;
            }
        }
        else if (style == RoofStyle.FlatClay)
        {
            // Trowel patches in clusters.
            for (float at = x + 9f; at < x + width - 14f && quads < 14; at += 46f)
            {
                Fill(batch, at, y + 9f, 9f, 2f, s_clayShade, alpha);
                Fill(batch, at + 4f, y + 12f, 7f, 2f, s_clayShade, alpha);
                Fill(batch, at + 2f, y + 8f, 6f, 1f, s_wallLight, alpha);
                quads += 3;
            }
        }
        else
        {
            // Timber frame: a post on every tile edge that no window covers, and a brace at each end.
            for (int column = span.X0; column <= span.X1; column++)
            {
                float at = column * _tileSize;
                if (CoveredByWindow(windows, at))
                {
                    continue;
                }

                float left = Math.Clamp(at - 1.5f, x, x + width - 3f);
                Fill(batch, left, y, 3f, Height - 3f, s_beam, alpha);
                Fill(batch, left, y + 4f, 1f, Height - 7f, s_wallLight, alpha);
                quads += 2;
            }

            Fill(batch, x, y + 3f, width, 2f, s_beam, alpha);
            quads++;
        }

        Fill(batch, x, y, 2f, Height - 3f, s_wallLight, alpha);
        Fill(batch, x + width - 2f, y, 2f, Height - 3f, s_wallShade, alpha);
        Fill(batch, x, y1 - 3f, width, 3f, s_plinth, alpha);
        Fill(batch, x, y1 - 3f, width, 1f, s_wallLight, alpha);
        return quads + 4;
    }

    private static bool CoveredByWindow(ReadOnlySpan<Window> windows, float x)
    {
        for (int i = 0; i < windows.Length; i++)
        {
            if (MathF.Abs(windows[i].X - x) < 9f)
            {
                return true;
            }
        }

        return false;
    }

    private int DrawDoor(GeometryBatch batch, int column, int row, in StructureTile door, float alpha)
    {
        float cx = (column + 0.5f) * _tileSize;
        float y1 = (row + 1) * _tileSize;
        ColorRgba leaf = door.Type == StructureKind.StoneDoor ? s_stoneDoor : door.Type == StructureKind.MetalDoor ? s_metalDoor : s_woodDoor;

        Fill(batch, cx - 11f, y1 - 26f, 22f, 26f, s_outline, alpha);
        Fill(batch, cx - 10f, y1 - 25f, 20f, 25f, s_frame, alpha);
        Fill(batch, cx - 11f, y1 - 2f, 22f, 2f, s_brass.WithAlphaFactor(0.55f), alpha);
        if (door.DoorState != DoorState.Closed)
        {
            Fill(batch, cx - 8f, y1 - 23f, 16f, 21f, s_doorDark, alpha);
            Fill(batch, cx - 8f, y1 - 23f, 3f, 21f, leaf, alpha);
            return 5;
        }

        Fill(batch, cx - 8f, y1 - 23f, 16f, 21f, leaf, alpha);
        Fill(batch, cx - 8f, y1 - 23f, 16f, 2f, s_wallLight, alpha);
        Fill(batch, cx - 3f, y1 - 21f, 1f, 19f, s_wallShade, alpha);
        Fill(batch, cx + 2f, y1 - 21f, 1f, 19f, s_wallShade, alpha);
        Fill(batch, cx + 4f, y1 - 13f, 2f, 3f, s_brass, alpha);
        return 8;
    }

    private static int DrawWindow(GeometryBatch batch, in Window window, bool night, float alpha)
    {
        float left = window.X - (FrameSize * 0.5f) - 1f;
        float top = window.Y - (FrameSize * 0.5f) - 1f;
        const float Outer = FrameSize + 2f;
        bool lit = night && !window.Dark;

        Fill(batch, left - 1f, top - 1f, Outer + 2f, Outer + 2f, s_outline, alpha);
        Fill(batch, left, top, Outer, Outer, s_frame, alpha);
        Fill(batch, left + 2f, top + 2f, Outer - 4f, Outer - 4f, lit ? s_glassLit : s_glass, alpha);
        if (lit)
        {
            Fill(batch, left + 3f, top + 3f, Outer - 6f, Outer - 6f, s_glassCore, alpha);
        }
        else
        {
            // A diagonal glint in the upper left pane.
            Fill(batch, left + 4f, top + 2f, 2f, 2f, s_glint, alpha);
            Fill(batch, left + 2f, top + 4f, 2f, 2f, s_glint, alpha);
        }

        Fill(batch, window.X - 1f, top + 2f, 2f, Outer - 4f, s_frame, alpha);
        Fill(batch, left + 2f, window.Y - 1f, Outer - 4f, 2f, s_frame, alpha);
        Fill(batch, left - 1f, top + Outer, Outer + 2f, 2f, s_beam, alpha);
        Fill(batch, left - 1f, top + Outer, Outer + 2f, 1f, s_wallLight, alpha);
        return lit ? 8 : 9;
    }

    // A board on two chains under the eave, with the anvil of a smithy or the coin of a store.
    private static int DrawSign(GeometryBatch batch, RoofEmblem emblem, float cx, float eave, float alpha)
    {
        float top = eave + 6f;
        Fill(batch, cx - 8f, eave, 1f, 7f, s_iron, alpha);
        Fill(batch, cx + 7f, eave, 1f, 7f, s_iron, alpha);
        Fill(batch, cx - 12f, top - 1f, 24f, 16f, s_outline, alpha);
        Fill(batch, cx - 11f, top, 22f, 14f, s_beam, alpha);
        Fill(batch, cx - 11f, top, 22f, 1f, s_wallLight, alpha);
        if (emblem == RoofEmblem.Anvil)
        {
            Fill(batch, cx - 7f, top + 3f, 14f, 3f, s_stoneWall, alpha);
            Fill(batch, cx - 3f, top + 6f, 6f, 3f, s_stoneWall, alpha);
            Fill(batch, cx - 5f, top + 9f, 10f, 2f, s_stoneWall, alpha);
            return 8;
        }

        Fill(batch, cx - 3f, top + 2f, 6f, 10f, s_coin, alpha);
        Fill(batch, cx - 5f, top + 4f, 10f, 6f, s_coin, alpha);
        Fill(batch, cx - 3f, top + 4f, 6f, 6f, s_coinLight, alpha);
        Fill(batch, cx - 1f, top + 4f, 2f, 6f, s_coin, alpha);
        return 9;
    }

    private static void Fill(GeometryBatch batch, float x, float y, float width, float height, ColorRgba color, float alpha) =>
        batch.FillRectangle(new RectangleF(x, y, width, height), color.WithAlphaFactor(alpha));
}
