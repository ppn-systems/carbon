// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>
/// Draws the houses in view over the world (ADR-025): their ground shadows, then each front and roof, as opaque as
/// <see cref="RoofOpacity"/> says. Steady frames do not allocate.
/// </summary>
internal sealed class RoofRenderer(
    float tileSize,
    HousesInView houses,
    RoofOpacity opacity,
    FacadeRenderer facade,
    HouseShadowPainter shadows,
    RectRoofPainter rectRoofs,
    RunsRoofPainter runRoofs)
{
    private const float DrawMargin = 64f; // smoke above and the long shadow beside a house just off screen

    /// <summary>Gets or sets whether motion is reduced: chimney smoke stands still.</summary>
    public bool ReduceMotion { get; set; }

    /// <summary>
    /// Draws the ground shadows of the visible houses, before anything that stands on the ground is drawn. A default
    /// <paramref name="sun"/> draws the static strip of the Low preset.
    /// </summary>
    public void DrawShadows(GeometryBatch batch, Vector2 playerWorld, float minX, float minY, float maxX, float maxY, in SunShadow.State sun)
    {
        ArgumentNullException.ThrowIfNull(batch);
        for (int i = 0; i < houses.RoomCount; i++)
        {
            if (this.TryGetVisible(i, playerWorld, minX, minY, maxX, maxY, out float alpha))
            {
                shadows.Draw(batch, i, in sun, alpha);
            }
        }
    }

    /// <summary>
    /// Draws every visible house (front and roof). Windows light up above <see cref="FacadeRenderer.LitAt"/> of
    /// <paramref name="night"/>; a default <paramref name="sun"/> draws the static look of the Low preset.
    /// </summary>
    public void Draw(GeometryBatch batch, BuildingGrid grid, Vector2 playerWorld, float minX, float minY, float maxX, float maxY, float time, float night, in SunShadow.State sun)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(grid);
        bool moving = sun.Length > 0f; // no sun state is the Low preset: no smoke motion, no shingle joints
        float smokeTime = this.ReduceMotion || !moving ? 0f : time;
        for (int i = 0; i < houses.RoomCount; i++)
        {
            if (!this.TryGetVisible(i, playerWorld, minX, minY, maxX, maxY, out float alpha))
            {
                continue;
            }

            RoofRoom room = houses.Room(i);
            int building = houses.BuildingOf(i);
            bool snowed = houses.IsSnowed(building);
            int share = QuadBudget.Share(houses.RoomsIn(building), room.TileCount, houses.FloorTilesIn(building));
            int budget = share - facade.DrawFront(batch, grid, i, in room, night, alpha) - 2;
            if (room.IsRectangular)
            {
                rectRoofs.Draw(batch, in room, smokeTime, alpha, budget, joints: moving, snowed);
            }
            else
            {
                runRoofs.Draw(batch, i, room.Style, alpha, budget, joints: moving, snowed);
            }
        }
    }

    private bool TryGetVisible(int room, Vector2 playerWorld, float minX, float minY, float maxX, float maxY, out float alpha)
    {
        RoofRoom r = houses.Room(room);
        alpha = 0f;
        if ((r.MaxX + 1) * tileSize < minX - DrawMargin || r.MinX * tileSize > maxX + DrawMargin ||
            (r.MaxY + 1) * tileSize < minY - DrawMargin || r.MinY * tileSize > maxY + DrawMargin)
        {
            return false;
        }

        alpha = opacity.Of(houses.BuildingOf(room), playerWorld);
        return alpha > 0.01f;
    }
}
