// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Maps.Building.Storage;

namespace Carbon.Abstractions.World.Snapshots;

/// <summary>One storage chest's contents for a watching player (ADR-072).</summary>
/// <param name="Status">Outcome of the request this answers (<see cref="OpStatus.Ok"/> for pushes).</param>
/// <param name="TileX">World tile X of the chest.</param>
/// <param name="TileY">World tile Y of the chest.</param>
/// <param name="Chest">Cloned chest contents (<see langword="null"/> when empty).</param>
public readonly record struct ChestStatusSnapshot(
    OpStatus Status,
    int TileX,
    int TileY,
    ChestState? Chest);
