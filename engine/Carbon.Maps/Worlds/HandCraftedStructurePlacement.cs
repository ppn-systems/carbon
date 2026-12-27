// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;

namespace Carbon.Maps.Worlds;

/// <summary>Static structure placement inside a hand-crafted map (ADR-050).</summary>
public readonly record struct HandCraftedStructurePlacement(
    int TileX,
    int TileY,
    StructureKind Type,
    StructureKind FloorBeneath);
