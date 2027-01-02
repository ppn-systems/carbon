// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;

namespace Carbon.Maps.Landmarks.Places;

/// <summary>One piece of a ruin, from the ruin's tile.</summary>
/// <param name="X">Tiles east of it.</param>
/// <param name="Y">Tiles south of it.</param>
/// <param name="Kind">What stands there.</param>
internal readonly record struct RuinPiece(int X, int Y, StructureKind Kind);
