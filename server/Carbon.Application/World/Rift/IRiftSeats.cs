// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Items;

namespace Carbon.Application.World.Rift;

/// <summary>The zones a party setting out takes its seats in; a test stands in for one that fails.</summary>
internal interface IRiftSeats
{
    /// <summary>Takes a free zone for a run whose members are still on the way.</summary>
    /// <returns>The zone, or -1 when all are in use; <paramref name="entries"/> is where each member enters it.</returns>
    int TryReserveRift(
        long partyId, int tier, RiftModifier first, RiftModifier second, IReadOnlyList<(Guid Id, string Name)> members,
        out Vector2[] entries);

    /// <summary>Starts the clock once the members have been brought in; fewer than two call the run off.</summary>
    void BeginRift(int zone, long partyId, IReadOnlyList<Guid> arrived);
}
