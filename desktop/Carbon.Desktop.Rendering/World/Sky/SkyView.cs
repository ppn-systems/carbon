// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Sky;

/// <summary>What every part of the sky is drawn for in one frame, one value handed to all.</summary>
/// <param name="Bounds">The part of the world the camera shows.</param>
/// <param name="Camera">The camera's centre, which the far layers follow in part.</param>
/// <param name="Time">Animation clock in seconds.</param>
/// <param name="Hour">Hour of the day, 0 to 24.</param>
/// <param name="Night">How far into night, 0 to 1.</param>
/// <param name="Rain">How hard it rains, 0 to 1.</param>
/// <param name="TileSize">Side of a tile in world units.</param>
/// <param name="Cell">Side of one art pixel in world units; every edge of the sky lies on multiples of it.</param>
/// <param name="Low">The preset draws static shapes only.</param>
/// <param name="ReduceMotion">Clouds drift, stones and vines stand still and no star falls.</param>
internal readonly record struct SkyView(
    RectangleF Bounds,
    Vector2 Camera,
    float Time,
    float Hour,
    float Night,
    float Rain,
    float TileSize,
    float Cell,
    bool Low,
    bool ReduceMotion)
{
    /// <summary>The art pixel of a view that does not snap to one.</summary>
    public const float DefaultCell = 1.5f;

    /// <summary>
    /// Gets the side of the art pixel the island's shapes are made in: the view's own at the camera's resting zoom, so
    /// an easing zoom neither changes nor remakes them.
    /// </summary>
    public float Unit { get; init; } = DefaultCell;

    /// <summary>Returns the art pixel at or left of a world coordinate.</summary>
    public int CellOf(float world) => (int)System.MathF.Floor(world / this.Cell);

    /// <summary>Returns the first art pixel of side <paramref name="cell"/> whose centre lies at or past a world coordinate.</summary>
    public static int FirstCell(float world, float cell) => (int)System.MathF.Ceiling((world / cell) - 0.5f);
}
