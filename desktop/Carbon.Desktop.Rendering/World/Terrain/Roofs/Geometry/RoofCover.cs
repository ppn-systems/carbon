// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Structures;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;

/// <summary>
/// What a roof that still shows does to what lies under it: a figure on its floor is drawn before every part of it, and
/// what would be drawn over the whole frame at such a place is left out.
/// </summary>
internal sealed class RoofCover(float tileSize, HousesInView houses, RoofArea area, RoofOpacity opacity) : IRoofCover
{
    // A roof fainter than this is not drawn at all.
    private const float Shown = 0.01f;

    // A figure under a roof sorts this far north of the first foot line of its room, behind fronts and roof parts alike,
    // and keeps its order among the others inside by the little that is added.
    private const float UnderRoof = 0.25f;
    private const float InsideOrder = 1f / 4096f;

    /// <summary>Gets whether <paramref name="at"/> is on a floor under a roof that shows.</summary>
    public bool Hides(Vector2 at) => this.TryGetCoveredRoom(at, out _);

    /// <summary>
    /// Gets the line a figure at <paramref name="at"/> is sorted by: <paramref name="footY"/>, or, for one under a roof, a
    /// line north of every part of that roof, so that the whole roof is drawn over it.
    /// </summary>
    public float SortY(Vector2 at, float footY)
    {
        if (!this.TryGetCoveredRoom(at, out int room))
        {
            return footY;
        }

        float line = area.FirstFootLine(room);
        return footY < line - UnderRoof ? footY : line - UnderRoof + ((footY - line) * InsideOrder);
    }

    private bool TryGetCoveredRoom(Vector2 at, out int room)
    {
        int tx = (int)MathF.Floor(at.X / tileSize);
        int ty = (int)MathF.Floor(at.Y / tileSize);
        room = -1;
        return houses.IsFloorTile(tx, ty) && houses.TryGetRoomOfTile(tx, ty, out room) && opacity.Of(houses.BuildingOf(room)) > Shown;
    }
}
