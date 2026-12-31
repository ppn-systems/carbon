// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core;
using Carbon.Application.World.Storage;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Storage;

namespace Carbon.Application.World.SeaPlaces;

/// <summary>
/// Whether a sea chest is shut (ADR-211 D4). It is open only for the refill hours after the last guard fell: shut until
/// the first fall, and shut again once those hours are over, until the guards fall again. The time of the fall is the
/// chest's own fill time, saved with its chunk, so a restart changes nothing. Call under the world lock.
/// </summary>
internal sealed class SeaChestLock(ChestHalvesReader halves, WorldTables tables, TimeProvider time) : IChestLock
{
    /// <inheritdoc />
    public StructureKind Seals => StructureKind.SeaChest;

    /// <inheritdoc />
    public bool IsShut(int tileX, int tileY)
    {
        if (tables.Treasure?.Settings.SeaPlaces is not { } settings ||
            !halves.TryGetContents(tileX, tileY, out ChestState? chest) || chest!.FilledAtUnixMs == 0L)
        {
            return true;
        }

        return time.GetUtcNow().ToUnixTimeMilliseconds() - chest.FilledAtUnixMs >= (long)(settings.RefillHours * 3_600_000d);
    }
}
