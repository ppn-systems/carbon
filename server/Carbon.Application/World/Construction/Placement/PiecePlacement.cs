// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;

namespace Carbon.Application.World.Construction.Placement;

/// <summary>The piece a builder wants on a tile.</summary>
/// <param name="TileX">Tile it is placed on.</param>
/// <param name="TileY">Tile it is placed on.</param>
/// <param name="Type">What is placed.</param>
/// <param name="Rotation">Which way it faces.</param>
internal readonly record struct PiecePlacement(int TileX, int TileY, StructureKind Type, StructureRotation Rotation);
