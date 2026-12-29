// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Players;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Maps.Building.Beds;

namespace Carbon.Application.World.Needs;

/// <summary>The beds others lie in, as one player sees them (ADR-206 D3). Call under the world lock.</summary>
internal readonly struct OtherSleepers(PlayerSet players, PlayerState asker) : IBedOccupancy
{
    public bool IsTaken(in BedPlace bed)
    {
        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            PlayerState other = pair.Value;
            if (!ReferenceEquals(other, asker) &&
                other.RestMode is RestMode.Sleeping or RestMode.SleepingComfortable &&
                other.RestBedTileX == bed.AnchorX && other.RestBedTileY == bed.AnchorY)
            {
                return true;
            }
        }

        return false;
    }
}
