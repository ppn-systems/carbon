// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Persistence.Identity;

namespace Carbon.Application.World.Players.Ports;

/// <summary>The saves a departure and a join meet.</summary>
internal interface ILeavingSaves
{
    /// <summary>Drops the character's pending save.</summary>
    bool Discard(Guid characterId);

    /// <summary>Takes the snapshot a leaving player saves.</summary>
    void SnapshotOnLeave(PlayerState state);

    /// <summary>Finds what still waits to be saved for the character.</summary>
    bool TryGetPending(Dictionary<ulong, PlayerState>.ValueCollection players, Guid characterId, out CharacterRecord? character);
}
