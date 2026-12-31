// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;
using Carbon.Desktop.Rendering.World.Terrain.Roofs.Painters;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>
/// Draws the houses in view (ADR-025): their ground shadows, then each front and roof as <see cref="HouseLayer"/>s the
/// caller sorts with everything that stands, as opaque as <see cref="RoofOpacity"/> says. Steady frames do not allocate.
/// </summary>
internal sealed class RoofRenderer(
    float tileSize,
    HousesInView houses,
    IrregularRoofLayout layout,
    RoofArea area,
    RoofOpacity opacity,
    FacadeRenderer facade,
    HouseShadowPainter shadows,
    RectRoofPainter rectRoofs,
    RunsRoofPainter runRoofs)
{
    private const float DrawMargin = 64f; // smoke above and the long shadow beside a house just off screen

    private const int Uncounted = -1;

    // A front lies under the roof on the same line, and both under whoever stands on it.
    private const float FrontBias = 0.02f;
    private const float RoofBias = 0.01f;

    // The quads the fronts of each room take this frame, counted before the first layer of the room is drawn (the roof has
    // the rest of the room's share), and the shingles the rows of an irregular roof have taken of that.
    private readonly List<int> _frontQuads = new(128);
    private readonly List<int> _shingles = new(128);

    /// <summary>Gets or sets whether motion is reduced: chimney smoke stands still.</summary>
    public bool ReduceMotion { get; set; }

    /// <summary>Gets or sets what the weather has left on the roofs of the frame.</summary>
    public GroundWeather Weather { get; set; }

    /// <summary>
    /// Draws the ground shadows of the visible houses, before anything that stands on the ground is drawn. A default
    /// <paramref name="sun"/> draws the static strip of the Low preset.
    /// </summary>
    public void DrawShadows(GeometryBatch batch, in ViewBounds view, in SunShadow.State sun)
    {
        ArgumentNullException.ThrowIfNull(batch);
        for (int i = 0; i < houses.RoomCount; i++)
        {
            float alpha = opacity.FrontOf(houses.BuildingOf(i));
            if (alpha > 0.01f && this.IsInView(i, in view))
            {
                shadows.Draw(batch, i, in sun, alpha);
            }
        }
    }

    /// <summary>Fills <paramref name="into"/> with the layers of the houses in view, for the caller to sort and draw.</summary>
    public void CollectLayers(List<HouseLayer> into, in ViewBounds view)
    {
        ArgumentNullException.ThrowIfNull(into);
        into.Clear();
        _frontQuads.Clear();
        _shingles.Clear();
        for (int i = 0; i < houses.RoomCount; i++)
        {
            _frontQuads.Add(Uncounted);
            _shingles.Add(0);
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

    /// <summary>
    /// Draws one layer. The fronts of a room are drawn before its roof. Windows light up above
    /// <see cref="FacadeRenderer.LitAt"/> of <paramref name="night"/>; a default <paramref name="sun"/> draws the static
    /// look of the Low preset.
    /// </summary>
    public void DrawLayer(
        GeometryBatch batch, BuildingGrid grid, in HouseLayer layer, float time, float night, in SunShadow.State sun, in WindField wind)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(grid);
        RoofRoom room = houses.Room(layer.Room);
        int building = houses.BuildingOf(layer.Room);
        if (_frontQuads[layer.Room] == Uncounted)
        {
            _frontQuads[layer.Room] = this.CountFronts(grid, layer.Room, in room, night);
        }

        if (!layer.IsRoof)
        {
            _ = facade.DrawFront(batch, grid, layer.Room, layer.Row, in room, night, opacity.FrontOf(building));
            return;
        }

        bool moving = sun.Length > 0f; // no sun state is the Low preset: no smoke motion, no shingle joints
        bool snowed = houses.IsSnowed(building);
        // With reduced motion the smoke of a chimney rises and is not carried.
        RoofSky sky = new(
            snowed, this.ReduceMotion || !moving ? wind.Sheltered : wind, snowed ? 0f : this.Weather.Wet, snowed ? this.Weather.Snow : 0f);
        int share = QuadBudget.Share(houses.RoomsIn(building), room.TileCount, houses.FloorTilesIn(building));
        int budget = share - _frontQuads[layer.Room] - 2;
        float alpha = opacity.Of(building);
        if (room.IsRectangular)
        {
            rectRoofs.Draw(batch, layer.Room, in room, !moving ? 0f : time, alpha, budget, joints: moving, in sky);
        }
        else
        {
            int spent = _shingles[layer.Room];
            runRoofs.Draw(batch, layer.Room, layer.Row, in room, alpha, budget, ref spent, joints: moving, in sky);
            _shingles[layer.Room] = spent;
        }
    }

    private int CountFronts(BuildingGrid grid, int room, in RoofRoom info, float night)
    {
        int quads = 0;
        foreach (int row in facade.RowsOf(room))
        {
            quads += facade.CountFront(grid, room, row, in info, night);
        }

        return quads;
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

    private bool IsInView(int room, in ViewBounds view)
    {
        RoofRoom r = houses.Room(room);
        return view.Grown(DrawMargin).Overlaps(r.MinX * tileSize, r.MinY * tileSize, (r.MaxX + 1) * tileSize, (r.MaxY + 1) * tileSize);
    }
}
