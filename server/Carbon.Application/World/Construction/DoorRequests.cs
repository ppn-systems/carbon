// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Construction;

/// <summary>A player's hand on a door: reach and sight, then the toggle.</summary>
internal sealed class DoorRequests(Lock gate, TileReach reach, Doorways doors)
{
    /// <summary>Synchronous form used by the tick and tests; handlers submit a command (ADR-017).</summary>
    public WorldMutationOutcome TryToggle(ulong connectionId, int tileX, int tileY)
    {
        lock (gate)
        {
            if (!reach.TryResolveAlivePlayer(connectionId, tileX, tileY, out _, out WorldMutationOutcome failure))
            {
                return failure;
            }

            return doors.TryToggleLocked(tileX, tileY, out _, out uint revision)
                ? new WorldMutationOutcome(OpStatus.Ok, revision)
                : new WorldMutationOutcome(OpStatus.NotFound, 0);
        }
    }
}
