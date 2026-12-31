// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Desktop.Rendering.World.Terrain.Roofs.Painters;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;

/// <summary>
/// What lies on the flat clay roofs in view: which things of the household, and where <see cref="DeckThings"/> puts
/// them, paid for from the quads its house has for its things. Computed once per grid change; the painters only draw.
/// </summary>
internal sealed class DeckLayout(float tileSize, RoofArea area, SideEntrancePainter entrance, HouseShelf shelf)
{
    private readonly List<(int Start, int Count)> _rooms = new(64);
    private readonly List<DeckThing> _things = new(32);
    private readonly CompiledHouseArt[] _picks = new CompiledHouseArt[DeckThings.Most];

    /// <summary>Gets the revision of the shelf the things come from.</summary>
    public int ShelfRevision => shelf.Revision;

    /// <summary>Gets the things on the roof of room <paramref name="room"/>.</summary>
    public ReadOnlySpan<DeckThing> ThingsOf(int room) =>
        CollectionsMarshal.AsSpan(_things).Slice(_rooms[room].Start, _rooms[room].Count);

    /// <summary>Forgets every roof.</summary>
    public void Clear()
    {
        _rooms.Clear();
        _things.Clear();
    }

    /// <summary>
    /// Lays out the roof of the next room, in room order, once its runs are known; <paramref name="spare"/> is the quads
    /// its house still has for its things.
    /// </summary>
    public void AddRoom(in RoofRoom room, ref int spare)
    {
        int index = _rooms.Count;
        int start = _things.Count;
        if (room.Style == RoofStyle.FlatClay)
        {
            Span<DeckSpot> spots = stackalloc DeckSpot[DeckThings.Most];
            int count = room.IsRectangular ? this.PlaceOnRectangle(in room, spots) : this.PlaceOnRuns(index, in room, spots);
            for (int i = 0; i < count; i++)
            {
                if (_picks[i].Shapes.Length <= spare)
                {
                    spare -= _picks[i].Shapes.Length;
                    _things.Add(new DeckThing(_picks[i], spots[i].X, spots[i].Y));
                }
            }
        }

        _rooms.Add((start, _things.Count - start));
    }

    private int PlaceOnRectangle(in RoofRoom room, Span<DeckSpot> spots)
    {
        RectangleF roof = area.RectOf(in room);
        float inner = FlatRoofPainter.Parapet + FlatRoofPainter.InnerShade;
        RectangleF deck = new(
            roof.X + inner, roof.Y + inner, roof.Width - inner - FlatRoofPainter.Parapet, roof.Height - inner - FlatRoofPainter.Parapet);
        int tiles = (room.MaxX - room.MinX + 1) * (room.MaxY - room.MinY + 1);
        bool hasEntrance = room.DoorX != int.MinValue && room.DoorY != room.MaxY;
        int picked = shelf.Pick(HouseThingPlace.Deck, room.Use, HouseWalls.Clay, RoofHash.Of(roof.X, roof.Y), _picks);
        return DeckThings.Place(deck, tiles, hasEntrance ? entrance.AreaOf(in room) : default, default, 0f, 0f, spots[..picked]);
    }

    private int PlaceOnRuns(int index, in RoofRoom room, Span<DeckSpot> spots)
    {
        ReadOnlySpan<RoofRun> runs = area.RunsOf(index);
        int tiles = 0;
        float x0 = float.MaxValue;
        float y0 = float.MaxValue;
        float x1 = float.MinValue;
        float y1 = float.MinValue;
        foreach (ref readonly RoofRun run in runs)
        {
            tiles += (run.X1 - run.X0) * run.Rows;
            RectangleF rect = area.RectOf(in run);
            x0 = MathF.Min(x0, rect.X);
            y0 = MathF.Min(y0, rect.Y);
            x1 = MathF.Max(x1, rect.X + rect.Width);
            y1 = MathF.Max(y1, rect.Y + rect.Height);
        }

        if (tiles == 0)
        {
            return 0;
        }

        float inner = FlatRoofPainter.Parapet + FlatRoofPainter.InnerShade;
        RectangleF deck = new(x0 + inner, y0 + inner, x1 - x0 - (2f * inner), y1 - y0 - (2f * inner));
        int picked = shelf.Pick(HouseThingPlace.Deck, room.Use, HouseWalls.Clay, RoofHash.Of(x0, y0), _picks);
        return DeckThings.Place(deck, tiles, default, runs, tileSize, inner, spots[..picked]);
    }
}
