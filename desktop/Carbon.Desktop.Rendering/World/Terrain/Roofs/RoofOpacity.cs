// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>
/// How opaque the roof of a house is (ADR-027 revision 3): lifted off the building the player stands in, and fading in
/// with the distance from any other.
/// </summary>
internal sealed class RoofOpacity(HousesInView houses, PlayerPlace place, float tileSize)
{
    /// <summary>UI: distance in tiles from a building's walls beyond which its roof is fully opaque.</summary>
    internal const float FadeStartTiles = 3.5f;

    /// <summary>UI: opacity of a roof seen from right outside its walls (porch, yard, doorstep).</summary>
    internal const float NearAlpha = 0.3f;

    /// <summary>Gets whether the roof of the building is lifted off.</summary>
    public bool IsCutAway(int building) => building == place.Standing;

    /// <summary>Gets the opacity of the roof of a building for a player at a position.</summary>
    public float Of(int building, Vector2 playerWorld)
    {
        (int minX, int minY, int maxX, int maxY) = houses.BoundsOf(building);
        float px = playerWorld.X / tileSize;
        float py = playerWorld.Y / tileSize;
        float dx = MathF.Max(MathF.Max(minX - px, px - (maxX + 1)), 0f);
        float dy = MathF.Max(MathF.Max(minY - py, py - (maxY + 1)), 0f);
        return FadeFor(this.IsCutAway(building), MathF.Sqrt((dx * dx) + (dy * dy)));
    }

    /// <summary>Gets the opacity of the roof over a tile; 1 for a tile under no roof.</summary>
    public float OfTile(int tileX, int tileY, Vector2 playerWorld) =>
        houses.TryGetRoomOfTile(tileX, tileY, out int room) ? this.Of(houses.BuildingOf(room), playerWorld) : 1f;

    /// <summary>The roof opacity for a player outside a building at a distance (tiles) from its walls.</summary>
    /// <param name="inside">Whether the player stands in a room of the building.</param>
    /// <param name="distanceTiles">Distance from the player to the building's outline, in tiles.</param>
    /// <returns>0 inside; <see cref="NearAlpha"/> at the walls rising linearly to 1 at <see cref="FadeStartTiles"/>.</returns>
    internal static float FadeFor(bool inside, float distanceTiles) =>
        inside ? 0f : NearAlpha + ((1f - NearAlpha) * Math.Clamp(distanceTiles / FadeStartTiles, 0f, 1f));
}
