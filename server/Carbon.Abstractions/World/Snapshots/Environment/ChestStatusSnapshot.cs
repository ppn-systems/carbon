// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Maps.Building.Storage;

namespace Carbon.Abstractions.World.Snapshots.Environment;

/// <summary>One storage chest's contents for a watching player (ADR-072).</summary>
/// <param name="Status">Outcome of the request this answers (<see cref="OpStatus.Ok"/> for pushes).</param>
/// <param name="TileX">World tile X of the chest requested by the client.</param>
/// <param name="TileY">World tile Y of the chest requested by the client.</param>
/// <param name="Capacity">Total slot count (27 for single, 54 for paired double chest).</param>
/// <param name="Primary">Cloned primary half contents (<c>0..26</c>, or <see langword="null"/> when empty).</param>
/// <param name="Secondary">Cloned secondary half contents (<c>27..53</c>, or <see langword="null"/> when empty or single).</param>
public readonly record struct ChestStatusSnapshot(
    OpStatus Status,
    int TileX,
    int TileY,
    byte Capacity,
    ChestState? Primary,
    ChestState? Secondary = null);
