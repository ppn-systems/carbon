// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Maps.Building.Furnaces;

namespace Carbon.Abstractions.World.Snapshots.Environment;

/// <summary>One furnace's contents and smelt progress for a watching player (ADR-053).</summary>
/// <param name="Status">Outcome of the request this answers (<see cref="OpStatus.Ok"/> for pushes).</param>
/// <param name="TileX">World tile X of the furnace.</param>
/// <param name="TileY">World tile Y of the furnace.</param>
/// <param name="Furnace">The contents.</param>
/// <param name="ProgressSeconds">Seconds into the current smelt.</param>
/// <param name="SmeltSeconds">Seconds the current smelt takes (0 when idle).</param>
/// <param name="IsLit">Whether a smelt is burning.</param>
public readonly record struct FurnaceStatusSnapshot(
    OpStatus Status,
    int TileX,
    int TileY,
    FurnaceState Furnace,
    float ProgressSeconds,
    float SmeltSeconds,
    bool IsLit);
