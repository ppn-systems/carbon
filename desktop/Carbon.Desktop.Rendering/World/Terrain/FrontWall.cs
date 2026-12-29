// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>The front wall of one room, with what is in the way of anything hung on it.</summary>
internal readonly ref struct FrontWall
{
    public required BuildingGrid Grid { get; init; }

    public required ReadOnlySpan<HouseFrontLayout.Span> Spans { get; init; }

    public required ReadOnlySpan<HouseFrontLayout.Window> Windows { get; init; }

    /// <summary>Gets the tile the sign hangs on; its column is <see cref="int.MinValue"/> without one.</summary>
    public required (int Column, int Row) Sign { get; init; }

    public required float TileSize { get; init; }

    /// <summary>Gets whether each kind hangs once at most, so that no thing is seen twice (ADR-212 D2).</summary>
    public bool OneOfEach { get; init; }
}
