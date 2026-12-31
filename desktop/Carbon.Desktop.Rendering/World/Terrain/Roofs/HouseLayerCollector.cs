// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>
/// Which houses a view holds and the lines their fronts and roofs are sorted by, as <see cref="HouseLayer"/>s. Steady
/// frames do not allocate.
/// </summary>
internal sealed class HouseLayerCollector(
    float tileSize, HousesInView houses, IrregularRoofLayout layout, RoofArea area, RoofOpacity opacity, FacadeRenderer facade)
{
    private const float DrawMargin = 64f; // smoke above and the long shadow beside a house just off screen

    // A front lies under the roof on the same line, and both under whoever stands on it.
    private const float FrontBias = 0.02f;
    private const float RoofBias = 0.01f;

    /// <summary>Gets whether a room, or what it casts and breathes out, can be seen in the view.</summary>
    public bool IsInView(int room, in ViewBounds view)
    {
        RoofRoom r = houses.Room(room);
        return view.Grown(DrawMargin).Overlaps(r.MinX * tileSize, r.MinY * tileSize, (r.MaxX + 1) * tileSize, (r.MaxY + 1) * tileSize);
    }

    /// <summary>Fills <paramref name="into"/> with the layers of the houses in view, for the caller to sort and draw.</summary>
    public void Collect(List<HouseLayer> into, in ViewBounds view)
    {
        into.Clear();
        for (int i = 0; i < houses.RoomCount; i++)
        {
            if (opacity.Of(houses.BuildingOf(i)) <= 0.01f || !this.IsInView(i, in view))
            {
                continue;
            }

            foreach (int row in facade.RowsOf(i))
            {
                into.Add(new HouseLayer(((row + 1) * tileSize) - FrontBias, i, row, IsRoof: false));
            }

            RoofRoom room = houses.Room(i);
            if (room.IsRectangular)
            {
                into.Add(new HouseLayer(area.FootLineOf(in room) - RoofBias, i, room.MaxY, IsRoof: true));
                continue;
            }

            int from = into.Count;
            foreach (RoofRun run in layout.RunsOf(i))
            {
                int row = run.Row + run.Rows - 1;
                if (!HasRoofRow(into, from, row))
                {
                    into.Add(new HouseLayer(area.FootLineOf(in run) - RoofBias, i, row, IsRoof: true));
                }
            }
        }
    }

    private static bool HasRoofRow(List<HouseLayer> layers, int from, int row)
    {
        for (int i = from; i < layers.Count; i++)
        {
            if (layers[i].Row == row)
            {
                return true;
            }
        }

        return false;
    }
}
