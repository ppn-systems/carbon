// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Application.World.Core.Spatial;

namespace Carbon.Application.World.War.Diplomacy;

/// <summary>
/// What a guild war asks about players who stand in other worlds. Both questions lock those worlds, so neither is asked
/// under the war world's lock.
/// </summary>
/// <param name="journeys">Knows which world a player is in.</param>
/// <param name="lasting">Who is free in each world a fighter may leave from, by world id.</param>
/// <param name="unfit">Whether a player is in creative or god mode.</param>
/// <param name="doors">A stopping server takes nobody to war.</param>
internal sealed class WarRecruits(
    IWorldJourneys journeys,
    IReadOnlyDictionary<string, WarReadiness> lasting,
    Func<ulong, bool> unfit,
    ShutdownDoors doors)
{
    /// <summary>Gets whether a player is in creative or god mode and so may not sign up.</summary>
    public bool IsUnfit(ulong connectionId) => unfit(connectionId);

    /// <summary>
    /// Gets whether a player can be taken to a war right now: only from the lasting worlds, so a tower run or another
    /// instance keeps its player.
    /// </summary>
    public bool CanGo(ulong connectionId) =>
        !doors.IsClosed &&
        lasting.TryGetValue(journeys.WorldIdOf(connectionId), out WarReadiness? source) &&
        source.IsFreeForWar(connectionId);
}
