// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Desktop.Rendering.World.Terrain.Marks;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>
/// Where the fronts of the roofed rooms are: the runs of south wall that face the open, the tile each sign hangs on and
/// the windows, and the things the household keeps against the wall. All rooms are laid out against one set of used columns, so no room paints over a neighbour's window.
/// Computed once per grid change (<see cref="Clear"/>, then <see cref="AddRoom"/> in room order).
/// </summary>
internal sealed class HouseFrontLayout
{
    private const int MaxWindowsPerRoom = 6;
    private const int Liked = 12; // the kinds a household offers its wall, best first

    /// <summary>UI: height of the front in world pixels; the roof ends this far above the south edge of the house.</summary>
    internal const float Height = 30f;

    private readonly float _tileSize;
    private readonly List<Front> _fronts = new(64);
    private readonly List<Span> _spans = new(96);
    private readonly List<Window> _windows = new(192);
    private readonly List<(int Row, int Column)> _scratch = new(64);
    private readonly HashSet<(int X, int Y)> _claimed = new(256);
    private readonly HashSet<(uint House, CompiledHouseArt Art)> _hung = new(64);
    private readonly List<WallThing> _things = new(64);
    private readonly HouseShelf _shelf;
    private readonly CompiledHouseArt[] _picks = new CompiledHouseArt[Liked];

    /// <summary>Initializes a new instance of the <see cref="HouseFrontLayout"/> class.</summary>
    /// <param name="tileSize">Tile edge in world pixels.</param>
    /// <param name="shelf">The things there are for a house to keep.</param>
    public HouseFrontLayout(float tileSize, HouseShelf shelf)
    {
        _tileSize = tileSize;
        _shelf = shelf;
    }

    /// <summary>A run of south wall that faces the open: columns <see cref="X0"/> (inclusive) to <see cref="X1"/> (exclusive) of one row.</summary>
    internal readonly record struct Span(int X0, int X1, int Row);

    /// <summary>A window of a front: the centre of its frame, and whether it stays dark at night.</summary>
    internal readonly record struct Window(float X, float Y, bool Dark);

    // The front of one room: its spans, windows and the tile its sign hangs on.
    private readonly record struct Front(int SpanStart, int SpanCount, int WindowStart, int WindowCount, int SignColumn, int SignRow, int ThingStart, int ThingCount);

    /// <summary>Gets the spans of the front of room <paramref name="room"/>.</summary>
    internal ReadOnlySpan<Span> SpansOf(int room) =>
        CollectionsMarshal.AsSpan(_spans).Slice(_fronts[room].SpanStart, _fronts[room].SpanCount);

    /// <summary>Gets the windows of the front of room <paramref name="room"/>.</summary>
    internal ReadOnlySpan<Window> WindowsOf(int room) =>
        CollectionsMarshal.AsSpan(_windows).Slice(_fronts[room].WindowStart, _fronts[room].WindowCount);

    /// <summary>Gets the things against the front of room <paramref name="room"/>.</summary>
    internal ReadOnlySpan<WallThing> ThingsOf(int room) =>
        CollectionsMarshal.AsSpan(_things).Slice(_fronts[room].ThingStart, _fronts[room].ThingCount);

    /// <summary>Gets the column the sign of room <paramref name="room"/> hangs on, or <see cref="int.MinValue"/>.</summary>
    internal int SignColumnOf(int room) => _fronts[room].SignColumn;

    /// <summary>Gets the row the sign of room <paramref name="room"/> hangs on.</summary>
    internal int SignRowOf(int room) => _fronts[room].SignRow;

    /// <summary>Gets the spans of every room laid out so far.</summary>
    internal ReadOnlySpan<Span> AllSpans => CollectionsMarshal.AsSpan(_spans);

    /// <summary>Forgets every front.</summary>
    public void Clear()
    {
        _fronts.Clear();
        _spans.Clear();
        _windows.Clear();
        _claimed.Clear();
        _hung.Clear();
        _things.Clear();
    }

    /// <summary>Lays out the front of the next room, in room order.</summary>
    /// <param name="grid">The building grid.</param>
    /// <param name="room">The room.</param>
    /// <param name="floor">The room's floor tiles.</param>
    /// <param name="roofed">Every floor and door tile under some roof.</param>
    /// <param name="house">A number of the whole house: its rooms like the same things, and none hangs one twice.</param>
    /// <param name="spare">The quads the house still has for its things.</param>
    public void AddRoom(
        BuildingGrid grid,
        in RoofRoom room,
        ReadOnlySpan<(int X, int Y)> floor,
        IReadOnlyDictionary<(int X, int Y), int> roofed,
        uint house,
        ref int spare)
    {
        // A south wall tile is a boundary with no roof or wall south of it, and belongs to one room only.
        _scratch.Clear();
        for (int i = 0; i < floor.Length; i++)
        {
            (int fx, int fy) = floor[i];
            for (int dy = 0; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int x = fx + dx;
                    int y = fy + dy;
                    if (grid.IsRoomBoundaryAt(x, y) && !grid.Roofs.IsNoRoofAt(x, y) && !grid.IsRoomBoundaryAt(x, y + 1) &&
                        !roofed.ContainsKey((x, y + 1)) && _claimed.Add((x, y)))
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

        int thingStart = _things.Count;
        int count = this.PickUnhung(in room, house);
        FrontWall wall = new()
        {
            Grid = grid,
            Spans = CollectionsMarshal.AsSpan(_spans)[spanStart..],
            Windows = CollectionsMarshal.AsSpan(_windows)[windowStart..],
            Sign = (signColumn, signRow),
            TileSize = _tileSize,
        };
        WallThingLayout.Place(in wall, _picks.AsSpan(0, count), ref spare, _things);
        for (int i = thingStart; i < _things.Count; i++)
        {
            _ = _hung.Add((house, _things[i].Art));
        }

        _fronts.Add(new Front(
            spanStart,
            _spans.Count - spanStart,
            windowStart,
            _windows.Count - windowStart,
            signColumn,
            signRow,
            thingStart,
            _things.Count - thingStart));
    }

    // What the household likes and no room of this house has hung yet, best first.
    private int PickUnhung(in RoofRoom room, uint house)
    {
        int picked = _shelf.Pick(HouseThingPlace.Wall, room.Use, HouseShelf.WallsOf(room.Style), house, _picks);
        int count = 0;
        for (int i = 0; i < picked; i++)
        {
            if (!_hung.Contains((house, _picks[i])))
            {
                _picks[count++] = _picks[i];
            }
        }

        return count;
    }

    internal static bool TryGetDoor(BuildingGrid grid, int x, int y, out StructureTile door) =>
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
}
