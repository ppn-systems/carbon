// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;

namespace Carbon.Maps.Underworld;

/// <summary>One piece of a ruin, from the ruin's tile.</summary>
/// <param name="X">Tiles east of it.</param>
/// <param name="Y">Tiles south of it.</param>
/// <param name="Kind">What stands there.</param>
/// <param name="Part">Tiles east of the anchor of its piece, for a piece several tiles wide.</param>
internal readonly record struct RuinPiece(int X, int Y, StructureKind Kind, int Part = 0);
