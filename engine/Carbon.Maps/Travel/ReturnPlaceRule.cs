// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Common.Worlds;

namespace Carbon.Maps.Travel;

/// <summary>Which place a journey into the town remembers for the way down (ADR-187 D7).</summary>
public static class ReturnPlaceRule
{
    /// <summary>
    /// Gets the place to remember, or <see langword="null"/> to keep what is stored. Only a journey from the open land into
    /// the town remembers one: the stone or balloon used, or else where the traveller stood. From the caverns the surface
    /// entrance already stored stays, and from every other world nothing changes.
    /// </summary>
    /// <param name="source">The kind of the world left.</param>
    /// <param name="sourceIsArena">Whether it is the tower, a rift or the battlefield.</param>
    /// <param name="target">The kind of the world entered.</param>
    /// <param name="standing">Where the traveller stood.</param>
    /// <param name="used">The tile of the stone or balloon used; <see langword="null"/> for a recall by scroll.</param>
    /// <param name="tileSize">World units of a tile.</param>
    public static Vector2? Remember(
        WorldKind source, bool sourceIsArena, WorldKind target, Vector2 standing, (int X, int Y)? used, float tileSize) =>
        source != WorldKind.Overworld || sourceIsArena || target != WorldKind.TownHub ? null
        : used is { } tile ? new Vector2((tile.X + 0.5f) * tileSize, (tile.Y + 0.5f) * tileSize)
        : standing;
}
