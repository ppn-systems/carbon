// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Props;

namespace Carbon.Maps.Caverns.Motherlodes;

/// <summary>The motherlode of one mine (ADR-194 D7): where its mass stands, its ore and what tells of it.</summary>
/// <param name="TileX">World tile X of the middle of the mass.</param>
/// <param name="TileY">World tile Y of the middle of the mass.</param>
/// <param name="Ore">The ore vein its ore is like; its tool and its yield are that vein's.</param>
/// <param name="OreColor">The colour its ore shows, packed RGBA.</param>
/// <param name="Seam">Rock tiles along the last stretch of the way there, which show the same seam.</param>
/// <param name="Mouths">Floor tiles far from the mass, reachable from it, that a pack comes out of.</param>
public sealed record MotherlodeSite(
    int TileX,
    int TileY,
    MapPropKind Ore,
    uint OreColor,
    ReadOnlyMemory<(int X, int Y)> Seam,
    ReadOnlyMemory<(int X, int Y)> Mouths);
