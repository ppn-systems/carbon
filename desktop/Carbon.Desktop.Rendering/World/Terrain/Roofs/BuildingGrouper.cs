// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>
/// Joins rooms whose outlines (interior plus walls) touch, which share a wall or a door, into one building, and asks the
/// ground in its middle whether snow lies on it.
/// </summary>
internal sealed class BuildingGrouper(ITileSource ground)
{
    private readonly ITileSource _ground = ground ?? throw new ArgumentNullException(nameof(ground));
    private readonly List<bool> _taken = new(64);
    private readonly List<int> _members = new(32);

    public void Group(HousesInView houses)
    {
        _taken.Clear();
        for (int i = 0; i < houses.RoomCount; i++)
        {
            _taken.Add(false);
        }

        for (int i = 0; i < houses.RoomCount; i++)
        {
            if (_taken[i])
            {
                continue;
            }

            RoofRoom first = houses.Room(i);
            TileBounds box = new(first.MinX, first.MinY, first.MaxX, first.MaxY);
            _taken[i] = true;
            _members.Clear();
            _members.Add(i);
            for (int next = 0; next < _members.Count; next++)
            {
                RoofRoom a = houses.Room(_members[next]);
                for (int j = 0; j < houses.RoomCount; j++)
                {
                    RoofRoom b = houses.Room(j);
                    if (!_taken[j] && a.MinX <= b.MaxX && a.MaxX >= b.MinX && a.MinY <= b.MaxY && a.MaxY >= b.MinY)
                    {
                        _taken[j] = true;
                        box = new TileBounds(
                            Math.Min(box.MinX, b.MinX), Math.Min(box.MinY, b.MinY), Math.Max(box.MaxX, b.MaxX), Math.Max(box.MaxY, b.MaxY));
                        _members.Add(j);
                    }
                }
            }

            bool snowed = SnowLand.Is(_ground.SampleTile((box.MinX + box.MaxX) >> 1, (box.MinY + box.MaxY) >> 1).Biome);
            houses.AddBuilding(_members, box, snowed);
        }
    }
}
