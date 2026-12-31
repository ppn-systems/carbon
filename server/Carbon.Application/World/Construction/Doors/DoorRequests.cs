// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Abstractions.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Construction.Doors;

/// <summary>A player's hand on a door: what the hand reaches (ADR-174), then the toggle.</summary>
internal sealed class DoorRequests(Lock gate, TileReach reach, Doorways doors)
{
    /// <summary>Synchronous form used by the tick and tests; handlers submit a command (ADR-017).</summary>
    public WorldMutationOutcome TryToggle(ulong connectionId, int tileX, int tileY)
    {
        lock (gate)
        {
            if (!reach.TryResolveAliveHand(connectionId, tileX, tileY, reach.BuildReach, out _, out WorldMutationOutcome failure))
            {
                return failure;
            }

            return doors.TryToggleLocked(tileX, tileY, out _, out uint revision)
                ? new WorldMutationOutcome(OpStatus.Ok, revision)
                : new WorldMutationOutcome(OpStatus.NotFound, 0);
        }
    }
}
