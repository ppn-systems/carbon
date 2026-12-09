// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Props;

namespace Carbon.Maps.Worlds;

/// <summary>Static prop placement inside a hand-crafted map (ADR-050).</summary>
public readonly record struct HandCraftedPropPlacement(
    int TileX,
    int TileY,
    MapPropKind Type,
    float Scale);
