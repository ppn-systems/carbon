// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;

namespace Carbon.Maps.Landmarks.Outposts;

/// <summary>One thing of a layout, relative to the banner.</summary>
/// <param name="X">Tiles east of the banner.</param>
/// <param name="Y">Tiles south of the banner.</param>
/// <param name="Piece">What stands there; <see cref="StructureKind.None"/> for a place of a guard.</param>
public readonly record struct OutpostSpot(int X, int Y, StructureKind Piece);
