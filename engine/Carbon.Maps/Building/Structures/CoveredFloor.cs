// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;

namespace Carbon.Maps.Building.Structures;

/// <summary>A floor a piece stands on, and whose it is (ADR-136 D4).</summary>
/// <param name="Type">The floor, <see cref="StructureKind.None"/> without one.</param>
/// <param name="OwnerId">Its owner (0 without a floor, or nobody's).</param>
public readonly record struct CoveredFloor(StructureKind Type, ulong OwnerId);
