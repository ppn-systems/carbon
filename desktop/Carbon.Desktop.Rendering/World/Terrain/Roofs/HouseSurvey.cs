// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>
/// Keeps the houses in view current: finds them again, and lays out their fronts and irregular roofs, when the grid
/// changed or the view left the scanned area. Steady frames do nothing.
/// </summary>
internal sealed class HouseSurvey(
    float tileSize,
    HousesInView houses,
    RoomFinder finder,
    BuildingGrouper grouper,
    HouseFrontLayout fronts,
    IrregularRoofLayout roofs,
    DeckLayout decks)
{
    private const int ScanMargin = 12;
    private const int ThingQuads = 60; // what the things of one house may cost

    private readonly List<int> _spare = new(64);
    private int _shelved = -1;

    private int _revision = -1;
    private TileBounds _scanned;

    public void Refresh(BuildingGrid grid, in ViewBounds view)
    {
        ArgumentNullException.ThrowIfNull(grid);
        int vMinX = (int)MathF.Floor(view.MinX / tileSize);
        int vMinY = (int)MathF.Floor(view.MinY / tileSize);
        int vMaxX = (int)MathF.Floor(view.MaxX / tileSize);
        int vMaxY = (int)MathF.Floor(view.MaxY / tileSize);
        bool inside = vMinX >= _scanned.MinX && vMinY >= _scanned.MinY && vMaxX <= _scanned.MaxX && vMaxY <= _scanned.MaxY;
        if (grid.Revision == _revision && decks.ShelfRevision == _shelved && inside)
        {
            return;
        }

        _revision = grid.Revision;
        _shelved = decks.ShelfRevision;
        _scanned = new TileBounds(vMinX - ScanMargin, vMinY - ScanMargin, vMaxX + ScanMargin, vMaxY + ScanMargin);
        houses.Clear();
        finder.Find(grid, _scanned, houses);
        grouper.Group(houses);
        HouseTrade.Read(grid, houses); // before the fronts, which hang the signs

        fronts.Clear();
        roofs.Clear();
        decks.Clear();
        _spare.Clear();
        for (int i = 0; i < houses.BuildingCount; i++)
        {
            _spare.Add(ThingQuads);
        }

        for (int i = 0; i < houses.RoomCount; i++)
        {
            RoofRoom room = houses.Room(i);
            int building = houses.BuildingOf(i);
            TileBounds bounds = houses.BoundsOf(building);
            int spare = _spare[building];
            fronts.AddRoom(grid, in room, houses.FloorOf(i), houses.RoofedTiles, RoofHash.Of(bounds.MinX, bounds.MinY), ref spare);
            _spare[building] = spare;
        }

        // Every front first: an irregular roof must leave a neighbour's front open too.
        for (int i = 0; i < houses.RoomCount; i++)
        {
            RoofRoom room = houses.Room(i);
            roofs.AddRoom(grid, in room, houses.FloorOf(i), fronts.AllSpans);

            // What the walls left of the house's quads is for its roof.
            int building = houses.BuildingOf(i);
            int spare = _spare[building];
            decks.AddRoom(in room, ref spare);
            _spare[building] = spare;
        }
    }
}
